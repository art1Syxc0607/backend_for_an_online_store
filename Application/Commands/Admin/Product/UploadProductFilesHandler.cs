using Application.DTOs.File;
using Application.Interfaces;
using Application.Validators.Common;
using Domain.Exceptions;
using MediatR;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Commands.Admin.Product;

public class UploadProductFilesHandler : IRequestHandler<UploadProductFilesCommand,
            List<FileUploadResponseDto>>
{
    private readonly IProductRepository _productRepository;
    private readonly IFileStorageService _fileStorageService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<UploadProductFilesHandler> _logger;

    public UploadProductFilesHandler(IProductRepository productRepository,
        IFileStorageService fileStorageService,
        IUnitOfWork unitOfWork,
        ILogger<UploadProductFilesHandler> logger)
    {
        _productRepository = productRepository;
        _fileStorageService = fileStorageService;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<List<FileUploadResponseDto>> Handle(UploadProductFilesCommand command, CancellationToken ct)
    {
        await _unitOfWork.BeginTransactionAsync(ct);

        try
        {
            // Lock the product row so concurrent uploads cannot overwrite each other's
            // URL lists (lost update on ImageUrls / VideoUrls).
            var product = await _productRepository.GetProductForUpdateAsync(command.ProductId, ct);
            if (product == null)
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                throw new NotFoundException($"Product with ID {command.ProductId} not found");
            }

            if (command.Files == null || command.Files.Count == 0)
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                throw new DomainException("No files specified for upload");
            }

            foreach (var file in command.Files)
            {
                if (!AllowedFileTypes.IsAllowed(file.ContentType))
                {
                    await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                    throw new DomainException($"Unsupported file type: {file.ContentType}");
                }
            }

            // ✅ Валидация ДО записи на диск — чтобы не оставить orphan-файлы
            product.EnsureCanAddFiles(command.Files.Count);

            var result = new List<FileUploadResponseDto>();
            var imageUrls = new List<string>();
            var videoUrls = new List<string>();
            var uploadedUrls = new List<string>();

            try
            {
                foreach (var file in command.Files)
                {
                    // Сохраняем файл
                    var url = await _fileStorageService.UploadFileAsync(
                        file.Stream,
                        file.FileName,
                        file.ContentType,
                        $"products/{command.ProductId}",
                        ct
                    );
                    uploadedUrls.Add(url);

                    // Определяем тип и сохраняем в соответствующую коллекцию
                    if (file.ContentType.StartsWith("image/"))
                        imageUrls.Add(url);
                    else if (file.ContentType.StartsWith("video/"))
                        videoUrls.Add(url);

                    result.Add(new FileUploadResponseDto
                    {
                        OriginalFileName = file.FileName,
                        FileUrl = url,
                        ContentType = file.ContentType,
                        Size = file.Length
                    });
                }

                // Обновляем продукт
                if (imageUrls.Any())
                    product.SetImageUrls(imageUrls);
                if (videoUrls.Any())
                    product.SetVideoUrls(videoUrls);

                await _unitOfWork.SaveChangesAsync(ct);
                await _unitOfWork.CommitTransactionAsync(ct);

                return result;
            }
            catch
            {
                // ✅ Компенсация: БД откатит SaveChanges, а файлы удаляем вручную
                await TryDeleteUploadedFilesAsync(uploadedUrls, CancellationToken.None);
                throw;
            }
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }

    private async Task TryDeleteUploadedFilesAsync(List<string> urls, CancellationToken ct)
    {
        if (urls.Count == 0)
            return;

        try
        {
            await _fileStorageService.DeleteMultipleFilesAsync(urls, ct);
        }
        catch (Exception ex)
        {
            // best-effort: файлы могли не удалиться, но основной сбой важнее
            _logger.LogError(ex,
                "Failed to roll back {Count} uploaded product file(s)", urls.Count);
        }
    }
}
