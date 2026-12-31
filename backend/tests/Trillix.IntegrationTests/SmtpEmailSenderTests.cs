using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Trillix.Application.Email;
using Trillix.Infrastructure.Email;

namespace Trillix.IntegrationTests;

/// <summary>The real sender against small local servers: no email leaves this computer.</summary>
public class SmtpEmailSenderTests
{
    private static readonly EmailMessage Message = new("dana@example.test", "Hello Dana", "<p>Hi</p>", "Hi");

    private static SmtpEmailSender Sender(int port, string host = "127.0.0.1", string userName = "") => new(
        Options.Create(new EmailOptions
        {
            Host = host, Port = port, From = "shop@example.test", UserName = userName, Password = "test-only",
            StorefrontUrl = "http://shop.test", AdminUrl = "http://admin.test"
        }),
        NullLogger<SmtpEmailSender>.Instance);

    private static TcpListener Listen(out int port)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        port = ((IPEndPoint)listener.LocalEndpoint).Port;
        return listener;
    }

    /// <summary>The least an SMTP server must say to accept one message, without encryption. Returns all it was sent.</summary>
    private static async Task<string> AcceptOneAsync(TcpListener listener, string recipientAnswer = "250 ok")
    {
        using var client = await listener.AcceptTcpClientAsync();
        using var reader = new StreamReader(client.GetStream(), Encoding.UTF8);
        await using var writer = new StreamWriter(client.GetStream()) { NewLine = "\r\n", AutoFlush = true };
        var received = new StringBuilder();
        var inBody = false;
        await writer.WriteLineAsync("220 test");
        while (await reader.ReadLineAsync() is { } line)
        {
            received.AppendLine(line);
            if (inBody && line != ".") continue;
            inBody = line == "DATA";
            await writer.WriteLineAsync(inBody ? "354 go" : line == "QUIT" ? "221 bye"
                : line.StartsWith("EHLO") ? "250-test\r\n250 AUTH PLAIN"   // offers a sign-in, but no encryption
                : line.StartsWith("RCPT") ? recipientAnswer : "250 ok");
            if (line == "QUIT") break;
        }
        return received.ToString();
    }

    [Fact]
    public async Task A_message_reaches_the_server()
    {
        using var listener = Listen(out var port);
        var server = AcceptOneAsync(listener);

        Assert.True(await Sender(port).SendAsync(Message));

        var received = await server.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Contains("RCPT TO:<dana@example.test>", received);
        Assert.Contains("Subject: Hello Dana", received);
    }

    [Fact]
    public async Task A_password_is_never_sent_without_encryption()
    {
        using var listener = Listen(out var port);
        var server = AcceptOneAsync(listener);

        Assert.False(await Sender(port, userName: "shop").SendAsync(Message));
        Assert.DoesNotContain("AUTH", await server.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task A_refused_recipient_answers_false()
    {
        using var listener = Listen(out var port);
        _ = AcceptOneAsync(listener, recipientAnswer: "550 no such user");
        Assert.False(await Sender(port).SendAsync(Message));
    }

    [Fact]
    public async Task A_closed_port_answers_false()
    {
        Listen(out var port).Stop();
        Assert.False(await Sender(port).SendAsync(Message));
    }

    [Fact]
    public async Task A_silent_server_answers_false_within_15_seconds()
    {
        using var listener = Listen(out var port);   // accepts the connection, then says nothing
        var timer = Stopwatch.StartNew();

        Assert.False(await Sender(port).SendAsync(Message));
        Assert.InRange(timer.Elapsed.TotalSeconds, 0, 15);
    }

    [Fact]
    public async Task Missing_settings_answer_false() => Assert.False(await Sender(25, host: "").SendAsync(Message));
}
