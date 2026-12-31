using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Trillix.Application.Email;

namespace Trillix.IntegrationTests;

/// <summary>Replaces the real sender for the whole run: keeps emails in memory, and fails for addresses starting with "fail".</summary>
public sealed class TestEmails : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();

    public Task<bool> SendAsync(EmailMessage message)
    {
        if (message.To.StartsWith("fail")) return Task.FromResult(false);
        _sent.Enqueue(message);
        return Task.FromResult(true);
    }

    /// <summary>The secret at the end of the link in the last email to this address.</summary>
    public string TokenFor(string to) =>
        Regex.Match(_sent.Last(m => m.To == to).Text, @"https?://\S+/([\w-]+)").Groups[1].Value;
}
