using Application.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Infrastructure.Services;

public class LocalFileStorageService : IFileStorageService
{
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<LocalFileStorageService> _logger;
    

    public LocalFileStorageService(IWebHostEnvironment environment,
        ILogger<LocalFileStorageService> logger)
    {
        _environment = environment;
        _logger = logger;
    }

    public async Task<string> UploadFileAsync(
        Stream fileStream,
        string fileName,
        string contentType,
        string? subFolder = null,
        CancellationToken ct = default)
    {
        // 1. Определяем тип файла
        var fileType = GetFileType(contentType);
        var extension = Path.GetExtension(fileName);
        var uniqueName = $"{Guid.NewGuid():N}{extension}";

        // 2. Формируем путь с учётом типа
        var baseFolder = Path.Combine(_environment.WebRootPath, fileType);
        var targetFolder = string.IsNullOrEmpty(subFolder)
            ? baseFolder
            : Path.Combine(baseFolder, subFolder.Replace('/', Path.DirectorySeparatorChar));

        if (!Directory.Exists(targetFolder))
            Directory.CreateDirectory(targetFolder);

        // 3. Сохраняем файл
        var filePath = Path.Combine(targetFolder, uniqueName);
        var output = new FileStream(filePath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            await using (output)
                await fileStream.CopyToAsync(output, ct);
        }
        catch
        {
            try { File.Delete(filePath); }
            catch (Exception ex) { _logger.LogWarning(ex, "Failed to clean up incomplete upload {Path}", filePath); }
            throw;
        }

        // 4. Возвращаем относительный URL.
        // Хост и схема не должны попадать в БД: за прокси/в Docker они
        // зависят от окружения и могут давать неверный протокол.
        var urlPath = string.IsNullOrEmpty(subFolder) 
            ? $"/{fileType}/{uniqueName}"
            : $"/{fileType}/{subFolder}/{uniqueName}";

        return await GetFileUrlAsync(urlPath);
    }

    public Task<string> GetFileUrlAsync(string fileName)
    {
        // Всегда относительный URL: /images/..., /videos/...
        // Фронтенд и nginx проксируют эти пути на API.
        return Task.FromResult(fileName);
    }

    public Task DeleteFileAsync(string fileUrl, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(fileUrl))
            return Task.CompletedTask;

        // ✅ Извлекаем относительный путь.
        // URL может быть абсолютным (https://host/images/products/1/abc.jpg),
        // относительным (/images/products/1/abc.jpg) или одиночным именем.
        string relativePath;
        if (Uri.TryCreate(fileUrl, UriKind.Absolute, out var uri))
        {
            relativePath = uri.AbsolutePath;
        }
        else
        {
            relativePath = fileUrl;
        }

        // /images/products/1/abc.jpg → images/products/1/abc.jpg
        relativePath = relativePath.TrimStart('/');
        if (string.IsNullOrEmpty(relativePath))
            return Task.CompletedTask;

        var fullPath = Path.Combine(_environment.WebRootPath, relativePath.Replace('/', Path.DirectorySeparatorChar));

        var relative = Path.GetRelativePath(_environment.WebRootPath, fullPath);
        if (Path.IsPathRooted(relative) || relative.StartsWith("..", StringComparison.Ordinal))
            return Task.CompletedTask;

        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
            _logger.LogInformation("Deleted file: {FilePath}", fullPath);
        }

        return Task.CompletedTask;
    }

    public async Task DeleteMultipleFilesAsync(List<string> fileUrls, CancellationToken ct = default)
    {
        foreach (var url in fileUrls)
        {
            await DeleteFileAsync(url, ct);
        }
    }

    // ========== ВСПОМОГАТЕЛЬНЫЕ МЕТОДЫ ==========

    private string GetFileType(string contentType)
    {
        if (string.IsNullOrEmpty(contentType))
            return "images";

        if (contentType.StartsWith("image/"))
            return "images";

        if (contentType.StartsWith("video/"))
            return "videos";

        return "others";
    }

    // Дополнительный метод для проверки типа файла
    public bool IsImageFile(string contentType)
        => !string.IsNullOrEmpty(contentType) && contentType.StartsWith("image/");

    public bool IsVideoFile(string contentType)
        => !string.IsNullOrEmpty(contentType) && contentType.StartsWith("video/");
}
