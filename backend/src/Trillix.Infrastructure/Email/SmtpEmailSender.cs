using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using Trillix.Application.Email;

namespace Trillix.Infrastructure.Email;

public class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);   // a person is waiting for the answer
    private readonly EmailOptions _email = options.Value;

    public async Task<bool> SendAsync(EmailMessage message)
    {
        if (new[] { _email.Host, _email.From, _email.StorefrontUrl, _email.AdminUrl }.Any(string.IsNullOrWhiteSpace))
        {
            logger.LogWarning("Email not sent: set Email:Host, Email:From, Email:StorefrontUrl and Email:AdminUrl.");
            return false;
        }

        try
        {
            // The token stops the work itself. WaitAsync covers steps that ignore it, such as certificate checks,
            // and Task.Run covers steps that block.
            using var timeout = new CancellationTokenSource(Limit);
            var token = timeout.Token;
            await Task.Run(() => DeliverAsync(message, token)).WaitAsync(Limit);
            return true;
        }
        catch (Exception ex)
        {
            // Not the message itself: its link is a secret.
            logger.LogWarning("Email not sent: {Type}: {Error}", ex.GetType().Name, ex.Message);
            return false;
        }
    }

    private async Task DeliverAsync(EmailMessage message, CancellationToken timeout)
    {
        using var mail = new MimeMessage();
        mail.From.Add(new MailboxAddress(_email.FromName, _email.From));
        mail.To.Add(MailboxAddress.Parse(message.To));
        mail.Subject = message.Subject;
        mail.Body = new BodyBuilder { HtmlBody = message.Html, TextBody = message.Text }.ToMessageBody();

        var signIn = !string.IsNullOrEmpty(_email.UserName);
        // With a password, encryption is required rather than "if available". Without one it is a local test inbox.
        var security = _email.Port == 465 ? SecureSocketOptions.SslOnConnect
            : signIn ? SecureSocketOptions.StartTls
            : SecureSocketOptions.StartTlsWhenAvailable;

        using var smtp = new SmtpClient();
        await smtp.ConnectAsync(_email.Host, _email.Port, security, timeout);
        if (signIn) await smtp.AuthenticateAsync(_email.UserName, _email.Password, timeout);
        await smtp.SendAsync(new SmtpSendRequest(mail), timeout);
        // Accepted by now: a failed goodbye must not count as a failed email.
        try { await smtp.DisconnectAsync(true, timeout); }
        catch (Exception ex) { logger.LogDebug("The mail server closed badly after accepting the email: {Error}", ex.Message); }
    }
}
