using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;

namespace Trillix.IntegrationTests;

public class AuthTests(ApiFixture api)
{
    private static Task<HttpResponseMessage> SignIn(HttpClient client, string email, string password, string? tenantSlug) =>
        client.PostAsJsonAsync("/api/admin/auth/login", new { email, password, tenantSlug });

    [Fact]
    public async Task Staff_sign_in_and_reach_their_store()
    {
        var shop = await api.NewShopAsync();
        var email = $"sam@{shop.Slug}.test";
        await (await shop.Client.PostAsJsonAsync("/api/tenant/staff",
            new { fullName = "Sam Lee", email })).JsonAsync();
        await api.Anonymous().PostAsJsonAsync("/api/admin/auth/activate",
            new { token = api.Emails.TokenFor(email), password = "a-long-password" });

        var sam = await api.SignedInAsync(await SignIn(api.Anonymous(), email, "a-long-password", shop.Slug));
        Assert.Equal(shop.Slug, (await sam.GetJsonAsync("/api/tenant")).GetProperty("slug").GetString());

        Assert.Equal(HttpStatusCode.Unauthorized, (await SignIn(api.Anonymous(), email, "wrong-password", shop.Slug)).StatusCode);
        var other = await api.NewShopAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignIn(api.Anonymous(), email, "a-long-password", other.Slug)).StatusCode);
    }

    [Theory]
    [InlineData("/api/tenant")]
    [InlineData("/api/tenant/products")]
    [InlineData("/api/tenant/orders")]
    [InlineData("/api/tenant/dashboard")]
    [InlineData("/api/tenant/staff")]
    [InlineData("/api/platform/tenants")]
    public async Task Private_pages_need_a_token(string url) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Anonymous().GetAsync(url)).StatusCode);

    [Fact]
    public async Task A_store_token_cannot_manage_the_platform()
    {
        var shop = await api.NewShopAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await shop.Client.GetAsync("/api/platform/tenants")).StatusCode);
    }

    [Fact]
    public async Task Too_many_sign_ins_are_429()
    {
        await using var limited = api.App.WithWebHostBuilder(host => host.UseSetting("RateLimits:LoginsPerMinute", "3"));
        var client = limited.CreateClient();

        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++) codes.Add((await SignIn(client, "nobody@shop.test", "wrong-password", null)).StatusCode);

        Assert.Equal(
            [HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests], codes);
    }
}
