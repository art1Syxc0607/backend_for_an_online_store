namespace Application.Validators.Common;

/// <summary>
/// Ограничения на загружаемые файлы, общие для товаров и отзывов.
/// Разрешены только медиафайлы: изображения и видео.
/// </summary>
public static class AllowedFileTypes
{
    public const int MaxFiles = 8;

    public const int MaxFileSizeMb = 100;
    public const long MaxFileSizeBytes = MaxFileSizeMb * 1024L * 1024L;

    public const int MaxRequestSizeMb = 256;
    public const long MaxRequestSizeBytes = MaxRequestSizeMb * 1024L * 1024L;

    private static readonly Dictionary<string, string[]> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = [".jpg", ".jpeg"],
        ["image/png"] = [".png"],
        ["image/webp"] = [".webp"],
        ["image/gif"] = [".gif"],
        ["video/mp4"] = [".mp4"],
        ["video/webm"] = [".webm"],
        ["video/ogg"] = [".ogv", ".ogg"],
        ["video/quicktime"] = [".mov"]
    };

    public static bool IsAllowed(string? contentType) =>
        contentType != null && Extensions.ContainsKey(contentType);

    public static bool Matches(string fileName, string contentType, ReadOnlySpan<byte> header)
    {
        if (!Extensions.TryGetValue(contentType, out var extensions) ||
            !extensions.Contains(Path.GetExtension(fileName), StringComparer.OrdinalIgnoreCase))
            return false;

        return contentType.ToLowerInvariant() switch
        {
            "image/jpeg" => header.StartsWith((ReadOnlySpan<byte>)[0xff, 0xd8, 0xff]),
            "image/png" => header.StartsWith((ReadOnlySpan<byte>)[137, 80, 78, 71, 13, 10, 26, 10]),
            "image/gif" => header.StartsWith("GIF87a"u8) || header.StartsWith("GIF89a"u8),
            "image/webp" => header.StartsWith("RIFF"u8) && header.Length >= 12 && header[8..].StartsWith("WEBP"u8),
            "video/mp4" => header.Length >= 12 && header[4..].StartsWith("ftyp"u8)
                && (header[8..].StartsWith("iso"u8) || header[8..].StartsWith("mp4"u8)
                    || header[8..].StartsWith("avc1"u8) || header[8..].StartsWith("M4V "u8)),
            "video/quicktime" => header.Length >= 12 && header[4..].StartsWith("ftypqt  "u8),
            "video/webm" => header.StartsWith((ReadOnlySpan<byte>)[0x1a, 0x45, 0xdf, 0xa3])
                && header.IndexOf("webm"u8) >= 0,
            "video/ogg" => header.StartsWith("OggS"u8),
            _ => false
        };
    }
}
