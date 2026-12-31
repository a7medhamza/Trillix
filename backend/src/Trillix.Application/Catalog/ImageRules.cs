namespace Trillix.Application.Catalog;

/// <summary>What an uploaded image must be, for product photos and store logos.</summary>
public static class ImageRules
{
    public static readonly IReadOnlyDictionary<string, string> ContentTypes = new Dictionary<string, string>
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp"
    };

    public static string Extension(ImageUpload image) => Path.GetExtension(Path.GetFileName(image.FileName)).ToLowerInvariant();

    /// <summary>Why the image is refused, or null; its content is then back at the start, ready to store.</summary>
    public static async Task<string?> ErrorAsync(ImageUpload image, int maxMegabytes, CancellationToken ct)
    {
        var name = Path.GetFileName(image.FileName);
        var ext = Extension(image);
        if (image.Length <= 0 || image.Length > maxMegabytes * 1024L * 1024) return $"“{name}” must be between 1 byte and {maxMegabytes} MB.";
        if (!ContentTypes.ContainsKey(ext)) return $"“{name}”: only JPG, PNG and WEBP are allowed.";
        if (!await ImageSignature.IsValidAsync(image.Content, ext, ct)) return $"“{name}” is not a valid image.";
        image.Content.Position = 0;
        return null;
    }
}
