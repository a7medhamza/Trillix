using System.Globalization;
using System.Net;
using Trillix.Domain.Identity;
using Trillix.Domain.Ordering;
using Trillix.Domain.Tenancy;

namespace Trillix.Application.Email;

/// <summary>The emails the platform sends. Everything typed by people is encoded before it goes into the HTML.</summary>
public static class EmailTemplates
{
    public static EmailMessage StaffActivation(EmailOptions options, Tenant store, Staff staff, string token)
    {
        var link = $"{options.AdminUrl.TrimEnd('/')}/{store.Slug}/activate/{token}";
        return new EmailMessage(
            staff.Email,
            $"Activate your {store.Name} account",
            Page($"""
                <h1>Welcome to {Encode(store.Name)}</h1>
                <p>Hello {Encode(staff.FullName)}, an account was created for you. Choose your password to start using it.</p>
                {Button(link, "Choose my password")}
                <p>This link works once, for 48 hours. If you didn't expect this email, ignore it.</p>
                """),
            $"""
            Welcome to {store.Name}

            Hello {staff.FullName}, an account was created for you. Choose your password to start using it:
            {link}

            This link works once, for 48 hours. If you didn't expect this email, ignore it.
            """);
    }

    public static EmailMessage OrderConfirmation(EmailOptions options, Tenant store, Order order, string token)
    {
        var link = $"{options.StorefrontUrl.TrimEnd('/')}/{store.Slug}/orders/{token}";
        var rows = string.Concat(order.Lines.Select(l =>
            $"""<tr><td style="padding:4px 16px 4px 0">{l.Quantity} × {Encode(l.ProductName)}</td><td align="right">{Money(l.UnitPrice * l.Quantity)}</td></tr>"""));
        var lines = string.Join("\n", order.Lines.Select(l => $"{l.Quantity} × {l.ProductName}: {Money(l.UnitPrice * l.Quantity)}"));
        return new EmailMessage(
            order.CustomerEmail,
            $"Your {store.Name} order #{order.Number}",
            Page($"""
                <h1>Thank you for your order</h1>
                <p>Hello {Encode(order.CustomerName)}, {Encode(store.Name)} received your order <strong>#{order.Number}</strong>.</p>
                <table>{rows}<tr><td style="padding:4px 16px 4px 0"><strong>Total</strong></td><td align="right"><strong>{Money(order.Total)}</strong></td></tr></table>
                <p>Delivery address: {Encode(order.ShippingAddress)}<br>Payment: you pay on delivery.</p>
                {Button(link, "Confirm or track your order")}
                <p>Open that page to confirm your order or change the delivery address while it is new, or to cancel it until it ships. Anyone with the link can do the same, so keep it to yourself.</p>
                """),
            $"""
            Thank you for your order

            Hello {order.CustomerName}, {store.Name} received your order #{order.Number}.

            {lines}
            Total: {Money(order.Total)}

            Delivery address: {order.ShippingAddress}
            Payment: you pay on delivery.

            Confirm or track your order: {link}
            Open that page to confirm your order or change the delivery address while it is new, or to cancel it until it ships. Anyone with the link can do the same, so keep it to yourself.
            """);
    }

    private static string Page(string body) =>
        $"""<!DOCTYPE html><html lang="en"><body style="font-family:Arial,sans-serif;color:#111;max-width:560px;margin:0 auto;padding:24px">{body}</body></html>""";

    private static string Button(string link, string label) =>
        $"""<p><a href="{Encode(link)}" style="display:inline-block;padding:12px 20px;background:#111;color:#fff;text-decoration:none">{label}</a></p><p>Or open this address: {Encode(link)}</p>""";

    private static string Encode(string text) => WebUtility.HtmlEncode(text);
    private static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);
}
