using Application.Validators.Common;

namespace WebApi.Common;

/// <summary>
/// Единая проверка multipart-файлов для контроллеров товаров и отзывов.
/// </summary>
public static class FileUploadValidation
{
    public static async Task<string?> ValidateAsync(IReadOnlyCollection<IFormFile>? files, CancellationToken ct, bool required = false)
    {
        if (files == null || files.Count == 0)
            return required ? "No files uploaded" : null;

        if (files.Count > AllowedFileTypes.MaxFiles)
            return $"Maximum {AllowedFileTypes.MaxFiles} files allowed";

        var totalLength = 0L;

        foreach (var file in files)
        {
            if (file.Length == 0)
                return $"File '{file.FileName}' is empty";

            if (file.Length > AllowedFileTypes.MaxFileSizeBytes)
                return $"File '{file.FileName}' exceeds {AllowedFileTypes.MaxFileSizeMb}MB";

            if (!AllowedFileTypes.IsAllowed(file.ContentType))
                return $"File '{file.FileName}' has unsupported type: {file.ContentType}";

            await using var input = file.OpenReadStream();
            var header = new byte[Math.Min(256, file.Length)];
            await input.ReadExactlyAsync(header, ct);
            if (!AllowedFileTypes.Matches(file.FileName, file.ContentType, header))
                return "File extension, content type and signature must match a supported media format.";

            totalLength += file.Length;

            if (totalLength > AllowedFileTypes.MaxRequestSizeBytes)
                return $"Total upload size exceeds {AllowedFileTypes.MaxRequestSizeMb}MB";
        }

        return null;
    }
}
