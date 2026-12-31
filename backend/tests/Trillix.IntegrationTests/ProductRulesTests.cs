using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Trillix.IntegrationTests;

public class ProductRulesTests(ApiFixture api)
{
    [Fact]
    public async Task The_description_is_optional()
    {
        var shop = await api.NewShopAsync();
        var id = await shop.CreateProductAsync("P-1", stock: 5);   // the test form has no description
        Assert.Equal(JsonValueKind.Null, (await shop.ProductAsync(id)).GetProperty("description").ValueKind);
    }

    [Theory]
    [InlineData(null, true)]   // left out
    [InlineData("true", true)]
    [InlineData("false", false)]
    public async Task A_new_product_is_active_unless_told_otherwise(string? sent, bool active)
    {
        var shop = await api.NewShopAsync();
        var form = ApiFixture.ProductForm("Lamp", "L-1", stock: 5);   // the test form has no isActive
        if (sent is not null) form.Add(new StringContent(sent), "isActive");

        var created = await (await shop.Client.PostAsync("/api/tenant/products", form)).JsonAsync();
        Assert.Equal(active, (await shop.ProductAsync(created.GetProperty("id").GetGuid())).GetProperty("isActive").GetBoolean());
    }

    [Theory]
    [InlineData(null, "10", "name")]        // the answer says what is wrong
    [InlineData("201", "10", "name")]       // longer than the column
    [InlineData("Lamp", null, "")]          // never saved as a free product
    public async Task A_missing_or_too_long_field_is_refused(string? name, string? price, string mentions)
    {
        var shop = await api.NewShopAsync();
        var form = ApiFixture.Photos(1);
        if (name is not null) form.Add(new StringContent(name == "201" ? new string('x', 201) : name), "name");
        if (price is not null) form.Add(new StringContent(price), "price");
        form.Add(new StringContent("P-1"), "sku");
        form.Add(new StringContent("5"), "stockQuantity");

        var response = await shop.Client.PostAsync("/api/tenant/products", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(mentions, await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, (await shop.Client.GetJsonAsync("/api/tenant/products")).GetArrayLength());
    }

    [Fact]
    public async Task A_stale_edit_does_not_undo_a_sale()
    {
        var shop = await api.NewShopAsync();
        var id = await shop.CreateProductAsync("P-1", stock: 5);
        var opened = await shop.ProductAsync(id);
        await (await Shop.OrderAsync(api.Anonymous(), shop.Slug, id)).JsonAsync();

        Assert.Equal(HttpStatusCode.Conflict, (await shop.SaveProductAsync(opened, stock: 5)).StatusCode);
        Assert.Equal(4, await shop.StockAsync(id));
    }

    [Fact]
    public async Task Adding_a_photo_keeps_an_open_form_valid()
    {
        var shop = await api.NewShopAsync();
        var id = await shop.CreateProductAsync("P-1", stock: 5);
        var opened = await shop.ProductAsync(id);
        await (await shop.Client.PostAsync($"/api/tenant/products/{id}/images", ApiFixture.Photos(1))).JsonAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await shop.SaveProductAsync(opened, stock: 9)).StatusCode);
        Assert.Equal(9, await shop.StockAsync(id));
    }

    [Fact]
    public async Task A_deleted_products_sku_stays_taken()
    {
        var shop = await api.NewShopAsync();
        var id = await shop.CreateProductAsync("P-1", stock: 5);
        Assert.Equal(HttpStatusCode.NoContent, (await shop.Client.DeleteAsync($"/api/tenant/products/{id}")).StatusCode);

        var again = await shop.Client.PostAsync("/api/tenant/products", ApiFixture.ProductForm("Other name", "P-1", stock: 1));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task A_deleted_product_cannot_be_ordered_but_its_order_can_be_cancelled()
    {
        var shop = await api.NewShopAsync();
        var id = await shop.CreateProductAsync("P-1", stock: 5);
        await (await Shop.OrderAsync(api.Anonymous(), shop.Slug, id)).JsonAsync();
        await shop.Client.DeleteAsync($"/api/tenant/products/{id}");

        Assert.Equal(HttpStatusCode.Conflict, (await Shop.OrderAsync(api.Anonymous(), shop.Slug, id)).StatusCode);

        var order = Assert.Single((await shop.Client.GetJsonAsync("/api/tenant/orders")).EnumerateArray());
        var cancelled = await shop.Client.PutAsJsonAsync(
            $"/api/tenant/orders/{order.GetProperty("id").GetGuid()}/status", new { status = "Cancelled" });
        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
    }

    [Fact]
    public async Task A_photo_is_served_until_it_is_deleted()
    {
        var shop = await api.NewShopAsync();
        var id = await shop.CreateProductAsync("P-1", stock: 5, photos: 2);
        var photo = (await shop.ProductAsync(id)).GetProperty("images")[0];
        var url = $"/media/products/{photo.GetProperty("fileName").GetString()}";

        Assert.Equal(HttpStatusCode.OK, (await api.Anonymous().GetAsync(url)).StatusCode);
        await (await shop.Client.DeleteAsync($"/api/tenant/products/{id}/images/{photo.GetProperty("id").GetGuid()}")).JsonAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await api.Anonymous().GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Cancelling_an_order_restores_stock()
    {
        var shop = await api.NewShopAsync();
        var id = await shop.CreateProductAsync("P-1", stock: 5);
        await (await Shop.OrderAsync(api.Anonymous(), shop.Slug, id, quantity: 2)).JsonAsync();
        Assert.Equal(3, await shop.StockAsync(id));

        var orderId = (await shop.Client.GetJsonAsync("/api/tenant/orders"))[0].GetProperty("id").GetGuid();
        var cancelled = await shop.Client.PutAsJsonAsync($"/api/tenant/orders/{orderId}/status", new { status = "Cancelled" });

        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        Assert.Equal(5, await shop.StockAsync(id));
    }
}
