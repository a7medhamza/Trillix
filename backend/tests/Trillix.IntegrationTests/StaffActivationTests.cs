using System.Net;
using System.Net.Http.Json;

namespace Trillix.IntegrationTests;

public class StaffActivationTests(ApiFixture api)
{
    private static Task<HttpResponseMessage> Add(Shop shop, string email) =>
        shop.Client.PostAsJsonAsync("/api/tenant/staff", new { fullName = "Lee Park", email });

    private Task<HttpResponseMessage> Activate(string token) =>
        api.Anonymous().PostAsJsonAsync("/api/admin/auth/activate", new { token, password = "a-long-password" });

    private Task<HttpResponseMessage> SignIn(Shop shop, string email, string password) =>
        api.Anonymous().PostAsJsonAsync("/api/admin/auth/login", new { email, password, tenantSlug = shop.Slug });

    [Fact]
    public async Task Invited_staff_activate_then_sign_in()
    {
        var shop = await api.NewShopAsync();
        var email = $"lee@{shop.Slug}.test";
        var added = await (await Add(shop, email)).JsonAsync();
        Assert.True(added.GetProperty("emailSent").GetBoolean());
        Assert.True(added.GetProperty("staff").GetProperty("invited").GetBoolean());
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignIn(shop, email, "a-long-password")).StatusCode);

        var token = api.Emails.TokenFor(email);
        Assert.Equal(HttpStatusCode.NoContent, (await Activate(token)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await SignIn(shop, email, "a-long-password")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Activate(token)).StatusCode);   // one use
    }

    [Fact]
    public async Task A_failed_email_still_adds_the_member()
    {
        var shop = await api.NewShopAsync();
        var response = await Add(shop, $"fail@{shop.Slug}.test");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.False((await response.JsonAsync()).GetProperty("emailSent").GetBoolean());
        var member = Assert.Single((await shop.Client.GetJsonAsync("/api/tenant/staff")).EnumerateArray());
        Assert.True(member.GetProperty("invited").GetBoolean());
    }

    [Fact]
    public async Task Only_its_own_store_can_resend_the_link()
    {
        var (shop, other) = (await api.NewShopAsync(), await api.NewShopAsync());
        var email = $"lee@{shop.Slug}.test";
        var id = (await (await Add(shop, email)).JsonAsync()).GetProperty("staff").GetProperty("id").GetGuid();
        var first = api.Emails.TokenFor(email);

        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.PostAsync($"/api/tenant/staff/{id}/invite", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await shop.Client.PostAsync($"/api/tenant/staff/{id}/invite", null)).StatusCode);
        Assert.NotEqual(first, api.Emails.TokenFor(email));
    }
}
