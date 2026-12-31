namespace Trillix.Application.Email;

public class EmailOptions
{
    public const string SectionName = "Email";

    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string UserName { get; set; } = "";   // empty for a local test inbox
    public string Password { get; set; } = "";
    public string From { get; set; } = "";
    public string FromName { get; set; } = "Trillix";

    // Where the links in the emails lead. Never taken from the request: a caller can fake its host.
    public string StorefrontUrl { get; set; } = "";
    public string AdminUrl { get; set; } = "";
}
