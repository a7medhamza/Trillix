using System.Globalization;
using Trillix.Application.Email;
using Trillix.Domain.Identity;
using Trillix.Domain.Ordering;
using Trillix.Domain.Tenancy;

namespace Trillix.UnitTests;

public class EmailTemplatesTests
{
    private readonly EmailOptions _options = new() { AdminUrl = "https://admin.test/", StorefrontUrl = "https://shop.test" };
    private readonly Tenant _store = new() { Name = "Lamps & Co", Slug = "shop" };
    private readonly Staff _lee = new() { FullName = "Lee Park", Email = "lee@shop.test" };
    private readonly Order _order = new()
    {
        Number = 12,
        CustomerName = "Dana",
        CustomerEmail = "dana@example.test",
        ShippingAddress = "12 Main St",
        Total = 41.00m,
        Lines = { new OrderLine { ProductName = "Desk lamp", UnitPrice = 20.50m, Quantity = 2 } }
    };

    [Fact]
    public void Names_are_encoded()
    {
        _store.Name = _order.Lines[0].ProductName = _lee.FullName = "<b>x</b>";

        foreach (var html in new[]
                 {
                     EmailTemplates.OrderConfirmation(_options, _store, _order, "TOKEN").Html,
                     EmailTemplates.StaffActivation(_options, _store, _lee, "TOKEN").Html
                 })
        {
            Assert.Contains("&lt;b&gt;x&lt;/b&gt;", html);
            Assert.DoesNotContain("<b>x</b>", html);
        }
    }

    [Fact]
    public void The_links_use_the_configured_sites()
    {
        var activation = EmailTemplates.StaffActivation(_options, _store, _lee, "TOKEN");
        var confirmation = EmailTemplates.OrderConfirmation(_options, _store, _order, "TOKEN");

        Assert.Equal(("lee@shop.test", "dana@example.test"), (activation.To, confirmation.To));
        foreach (var body in new[] { activation.Html, activation.Text })
            Assert.Contains("https://admin.test/shop/activate/TOKEN", body);
        foreach (var body in new[] { confirmation.Html, confirmation.Text })
            Assert.Contains("https://shop.test/shop/orders/TOKEN", body);
    }

    [Fact]
    public void The_confirmation_lists_the_order()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");   // a server's own language must not change prices

        var email = EmailTemplates.OrderConfirmation(_options, _store, _order, "TOKEN");

        Assert.Contains("#12", email.Subject);
        foreach (var body in new[] { email.Html, email.Text })
            foreach (var part in new[] { "#12", "2 × Desk lamp", "41.00", "12 Main St", "confirm your order", "change the delivery address", "cancel it until it ships" })
                Assert.Contains(part, body);
    }
}
