using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Trillix.IntegrationTests;

public class OrderTrackingTests(ApiFixture api)
{
    private static string Link(Shop shop, string token) => $"/api/stores/{shop.Slug}/orders/{token}";

    private async Task<JsonElement> Place(Shop shop, Guid productId, string email) =>
        await (await Shop.OrderAsync(api.Anonymous(), shop.Slug, productId, email: email)).JsonAsync();

    private static async Task<Guid> OrderId(Shop shop) =>
        (await shop.Client.GetJsonAsync("/api/tenant/orders"))[0].GetProperty("id").GetGuid();   // newest first

    [Fact]
    public async Task The_emailed_link_opens_the_order()
    {
        var shop = await api.NewShopAsync();
        var email = $"dana@{shop.Slug}.test";
        var placed = await Place(shop, await shop.CreateProductAsync("LAMP", stock: 3), email);

        var token = api.Emails.TokenFor(email);
        var order = await api.Anonymous().GetJsonAsync(Link(shop, token));

        Assert.True(placed.GetProperty("emailSent").GetBoolean());
        Assert.Equal(token, placed.GetProperty("trackingToken").GetString());
        Assert.Equal(("New", true), (order.GetProperty("status").GetString(), order.GetProperty("canCancel").GetBoolean()));
        Assert.Equal("LAMP", Assert.Single(order.GetProperty("lines").EnumerateArray()).GetProperty("productName").GetString());
        foreach (var personal in new[] { "Dana", email, "12 Main St" }) Assert.DoesNotContain(personal, order.GetRawText());
    }

    [Fact]
    public async Task The_link_works_only_in_its_own_store()
    {
        var (shop, other) = (await api.NewShopAsync(), await api.NewShopAsync());
        var productId = await shop.CreateProductAsync("LAMP", stock: 3);
        var token = (await Place(shop, productId, "dana@example.test")).GetProperty("trackingToken").GetString()!;
        var shopper = api.Anonymous();

        foreach (var link in new[] { Link(other, token), Link(shop, "wrong") })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await shopper.GetAsync(link)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await shopper.PostAsync(link + "/cancel", null)).StatusCode);
        }
        Assert.Equal(2, await shop.StockAsync(productId));
    }

    [Fact]
    public async Task Staff_see_that_the_customer_cancelled()
    {
        var shop = await api.NewShopAsync();
        var productId = await shop.CreateProductAsync("LAMP", stock: 3);
        var token = (await Place(shop, productId, "dana@example.test")).GetProperty("trackingToken").GetString()!;
        var id = await OrderId(shop);
        await shop.Client.PutAsJsonAsync($"/api/tenant/orders/{id}/status", new { status = "Confirmed" });

        Assert.Equal(HttpStatusCode.NoContent, (await api.Anonymous().PostAsync(Link(shop, token) + "/cancel", null)).StatusCode);

        var order = await shop.Client.GetJsonAsync($"/api/tenant/orders/{id}");
        Assert.Equal(("Cancelled", "the customer"), (order.GetProperty("status").GetString(), order.GetProperty("lastChangedBy").GetString()));
        Assert.Equal(3, await shop.StockAsync(productId));
    }

    [Fact]
    public async Task Shipping_and_cancelling_at_once_never_does_both()
    {
        var shop = await api.NewShopAsync();
        var productId = await shop.CreateProductAsync("LAMP", stock: 100);
        var shopper = api.Anonymous();
        var stock = 100;

        for (var i = 0; i < 10; i++)
        {
            var token = (await Place(shop, productId, "dana@example.test")).GetProperty("trackingToken").GetString()!;
            var id = await OrderId(shop);
            await shop.Client.PutAsJsonAsync($"/api/tenant/orders/{id}/status", new { status = "Confirmed" });

            // Staff ship, while the customer clicks cancel twice.
            await Task.WhenAll(
                shop.Client.PutAsJsonAsync($"/api/tenant/orders/{id}/status", new { status = "Shipped" }),
                shopper.PostAsync(Link(shop, token) + "/cancel", null),
                shopper.PostAsync(Link(shop, token) + "/cancel", null));

            var status = (await shopper.GetJsonAsync(Link(shop, token))).GetProperty("status").GetString();
            Assert.Contains(status, new[] { "Shipped", "Cancelled" });
            if (status == "Shipped") stock--;
            Assert.Equal(stock, await shop.StockAsync(productId));
        }
    }

    [Fact]
    public async Task Staff_see_that_the_customer_confirmed()
    {
        var shop = await api.NewShopAsync();
        var token = (await Place(shop, await shop.CreateProductAsync("LAMP", stock: 3), "dana@example.test")).GetProperty("trackingToken").GetString()!;
        var id = await OrderId(shop);
        Assert.Equal(JsonValueKind.Null, (await shop.Client.GetJsonAsync($"/api/tenant/orders/{id}")).GetProperty("lastChangedBy").ValueKind);

        Assert.Equal(HttpStatusCode.NoContent, (await api.Anonymous().PostAsync(Link(shop, token) + "/confirm", null)).StatusCode);

        var order = await shop.Client.GetJsonAsync($"/api/tenant/orders/{id}");
        Assert.Equal(("Confirmed", "the customer"), (order.GetProperty("status").GetString(), order.GetProperty("lastChangedBy").GetString()));
    }

    [Fact]
    public async Task Staff_see_the_address_the_customer_changed()
    {
        var shop = await api.NewShopAsync();
        var token = (await Place(shop, await shop.CreateProductAsync("LAMP", stock: 3), "dana@example.test")).GetProperty("trackingToken").GetString()!;
        var id = await OrderId(shop);

        var answer = await api.Anonymous().PutAsJsonAsync(Link(shop, token) + "/address", new { shippingAddress = "5 Oak Ave" });
        Assert.Equal(HttpStatusCode.NoContent, answer.StatusCode);

        var order = await shop.Client.GetJsonAsync($"/api/tenant/orders/{id}");
        Assert.Equal(("New", "5 Oak Ave", "the customer"),
            (order.GetProperty("status").GetString(), order.GetProperty("shippingAddress").GetString(), order.GetProperty("lastChangedBy").GetString()));
        Assert.DoesNotContain("5 Oak Ave", (await api.Anonymous().GetJsonAsync(Link(shop, token))).GetRawText());   // still private
    }

    [Theory]
    [InlineData("address")]
    [InlineData("confirm")]
    [InlineData("cancel")]
    public void Customer_changes_are_rate_limited(string action)
    {
        var endpoint = api.App.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText!.EndsWith("/orders/{token}/" + action));
        Assert.NotNull(endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>());
    }

    [Fact]
    public async Task A_failed_email_still_places_the_order()
    {
        var shop = await api.NewShopAsync();
        var response = await Shop.OrderAsync(api.Anonymous(), shop.Slug, await shop.CreateProductAsync("LAMP", stock: 3), email: "fail@example.test");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var placed = await response.JsonAsync();
        Assert.False(placed.GetProperty("emailSent").GetBoolean());
        await api.Anonymous().GetJsonAsync(Link(shop, placed.GetProperty("trackingToken").GetString()!));   // the link works anyway
    }
}
