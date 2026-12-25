using System.Net;
using System.Net.Http.Json;

namespace Trillix.IntegrationTests;

public class StoreSeparationTests(ApiFixture api)
{
    [Fact]
    public async Task A_store_cannot_see_or_change_another_stores_data()
    {
        var (a, b) = (await api.NewShopAsync(), await api.NewShopAsync());
        var productId = await a.CreateProductAsync("A-1", stock: 5, photos: 2);
        await (await Shop.OrderAsync(api.Anonymous(), a.Slug, productId)).JsonAsync();
        var orderId = (await a.Client.GetJsonAsync("/api/tenant/orders"))[0].GetProperty("id").GetGuid();

        var product = await a.ProductAsync(productId);
        var order = await a.Client.GetJsonAsync($"/api/tenant/orders/{orderId}");
        var productUrl = $"/api/tenant/products/{productId}";
        var photoUrl = $"{productUrl}/images/{product.GetProperty("images")[1].GetProperty("id").GetGuid()}";

        var attempts = new Dictionary<string, HttpResponseMessage>
        {
            ["read product"] = await b.Client.GetAsync(productUrl),
            ["edit product"] = await b.SaveProductAsync(product, stock: 0),
            ["delete product"] = await b.Client.DeleteAsync(productUrl),
            ["add photo"] = await b.Client.PostAsync($"{productUrl}/images", ApiFixture.Photos(1)),
            ["set main photo"] = await b.Client.PutAsync($"{photoUrl}/primary", null),
            ["delete photo"] = await b.Client.DeleteAsync(photoUrl),
            ["read order"] = await b.Client.GetAsync($"/api/tenant/orders/{orderId}"),
            ["cancel order"] = await b.Client.PutAsJsonAsync($"/api/tenant/orders/{orderId}/status", new { status = "Cancelled" }),
        };

        Assert.All(attempts, a => Assert.True(a.Value.StatusCode == HttpStatusCode.NotFound, $"{a.Key}: {a.Value.StatusCode}"));
        Assert.Equal(0, (await b.Client.GetJsonAsync("/api/tenant/products")).GetArrayLength());
        Assert.Equal(0, (await b.Client.GetJsonAsync("/api/tenant/orders")).GetArrayLength());

        Assert.Equal(product.GetRawText(), (await a.ProductAsync(productId)).GetRawText());
        Assert.Equal(order.GetRawText(), (await a.Client.GetJsonAsync($"/api/tenant/orders/{orderId}")).GetRawText());
    }

    [Fact]
    public async Task A_product_of_another_store_cannot_be_ordered()
    {
        var (a, b) = (await api.NewShopAsync(), await api.NewShopAsync());
        var productId = await a.CreateProductAsync("A-1", stock: 5);

        Assert.Equal(HttpStatusCode.Conflict, (await Shop.OrderAsync(api.Anonymous(), b.Slug, productId)).StatusCode);
        Assert.Equal(5, await a.StockAsync(productId));
    }
}
