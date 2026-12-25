using Trillix.Application.Catalog;

namespace Trillix.UnitTests;

public class ImageSignatureTests
{
    private const string Jpg = "FFD8FFE000104A4649460001";
    private const string Png = "89504E470D0A1A0A0000000D";
    private const string Webp = "524946462400000057454250";   // RIFF....WEBP

    [Theory]
    [InlineData(Jpg, ".jpg", true)]
    [InlineData(Jpg, ".jpeg", true)]
    [InlineData(Png, ".png", true)]
    [InlineData(Webp, ".webp", true)]
    [InlineData(Png, ".jpg", false)]                          // the name lies about the content
    [InlineData("89504E470D0A1A0A000000", ".png", false)]     // 11 bytes: cut short
    [InlineData("524946462400000057415645", ".webp", false)]  // RIFF....WAVE: a sound file
    [InlineData("474946383961010001000000", ".gif", false)]
    public async Task The_content_must_match_the_extension(string hex, string extension, bool valid) =>
        Assert.Equal(valid, await ImageSignature.IsValidAsync(new MemoryStream(Convert.FromHexString(hex)), extension, CancellationToken.None));
}
