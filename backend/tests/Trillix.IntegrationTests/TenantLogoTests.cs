using System.Net;
using System.Text.Json;

namespace Trillix.IntegrationTests;

public class TenantLogoTests(ApiFixture api)
{
    [Fact]
    public async Task The_shop_shows_the_logo_the_platform_uploaded()
    {
        var shop = await api.NewShopAsync();
        var root = await api.SuperAdminAsync();
        var url = $"/api/platform/tenants/{shop.Id}/logo";
        async Task<JsonElement> Logo() => (await api.Anonymous().GetJsonAsync($"/api/stores/{shop.Slug}")).GetProperty("logo");
        Assert.Equal(JsonValueKind.Null, (await Logo()).ValueKind);

        Assert.Equal(HttpStatusCode.Forbidden, (await shop.Client.PutAsync(url, Form())).StatusCode);   // a store token, not the platform's
        Assert.Equal(HttpStatusCode.NoContent, (await root.PutAsync(url, Form())).StatusCode);

        var file = (await Logo()).GetString();
        Assert.Equal(HttpStatusCode.OK, (await api.Anonymous().GetAsync($"/media/products/{file}")).StatusCode);
        Assert.Equal(file, (await shop.Client.GetJsonAsync("/api/tenant")).GetProperty("logo").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await root.DeleteAsync(url)).StatusCode);
        Assert.Equal(JsonValueKind.Null, (await Logo()).ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, (await api.Anonymous().GetAsync($"/media/products/{file}")).StatusCode);
    }

    private static MultipartFormDataContent Form()
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];
        return new MultipartFormDataContent { { new ByteArrayContent(png), "image", "logo.png" } };
    }
}
