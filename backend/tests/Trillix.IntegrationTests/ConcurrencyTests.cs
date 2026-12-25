using System.Net;

namespace Trillix.IntegrationTests;

// The rules that only hold because of database locks and unique indexes.
public class ConcurrencyTests(ApiFixture api)
{
    private static async Task<Dictionary<HttpStatusCode, int>> AtOnce(int count, Func<int, Task<HttpResponseMessage>> send) =>
        (await Task.WhenAll(Enumerable.Range(0, count).Select(send))).CountBy(r => r.StatusCode).ToDictionary();

    [Fact]
    public async Task The_last_items_are_never_oversold()
    {
        var shop = await api.NewShopAsync();
        var productId = await shop.CreateProductAsync("LAST", stock: 5);
        var shopper = api.Anonymous();

        var answers = await AtOnce(12, _ => Shop.OrderAsync(shopper, shop.Slug, productId));

        Assert.Equal(new() { [HttpStatusCode.Created] = 5, [HttpStatusCode.Conflict] = 7 }, answers);
        Assert.Equal(0, await shop.StockAsync(productId));
        var numbers = (await shop.Client.GetJsonAsync("/api/tenant/orders")).EnumerateArray().Select(o => o.GetProperty("number").GetInt32());
        Assert.Equal([1, 2, 3, 4, 5], numbers.Order());
    }

    [Fact]
    public async Task One_sku_created_many_times_at_once_is_created_once()
    {
        var shop = await api.NewShopAsync();

        // Different names: only the SKU can clash.
        var answers = await AtOnce(8, i => shop.Client.PostAsync("/api/tenant/products", ApiFixture.ProductForm($"Race {i}", "RACE", stock: 1)));

        Assert.Equal(new() { [HttpStatusCode.Created] = 1, [HttpStatusCode.Conflict] = 7 }, answers);
        Assert.Equal(1, (await shop.Client.GetJsonAsync("/api/tenant/products")).GetArrayLength());
    }

    [Fact]
    public async Task Two_deletes_on_the_last_two_photos_keep_one()
    {
        var shop = await api.NewShopAsync();
        var productId = await shop.CreateProductAsync("PHOTOS", stock: 1, photos: 2);
        var ids = (await shop.ProductAsync(productId)).GetProperty("images").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToList();

        var answers = await AtOnce(2, i => shop.Client.DeleteAsync($"/api/tenant/products/{productId}/images/{ids[i]}"));

        Assert.Equal(new() { [HttpStatusCode.OK] = 1, [HttpStatusCode.Conflict] = 1 }, answers);
        var left = Assert.Single((await shop.ProductAsync(productId)).GetProperty("images").EnumerateArray());
        Assert.True(left.GetProperty("isPrimary").GetBoolean());
    }
}
