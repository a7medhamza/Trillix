namespace Trillix.Application.Email;

public sealed record EmailMessage(string To, string Subject, string Html, string Text);

public interface IEmailSender
{
    /// <summary>
    /// Sends now and says whether it worked; it never throws. Call it after saving, so that a mail problem can't undo
    /// or fail the work. There is no cancellation token on purpose: closing the browser must not stop the email.
    /// </summary>
    Task<bool> SendAsync(EmailMessage message);
}
