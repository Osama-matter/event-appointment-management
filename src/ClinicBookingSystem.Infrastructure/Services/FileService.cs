using ClinicBookingSystem.Application.Interfaces;
using ClinicBookingSystem.Domain.Exceptions;
using Microsoft.AspNetCore.Hosting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ClinicBookingSystem.Infrastructure.Services;

public class FileService : IFileService
{
    private readonly IWebHostEnvironment _environment;
    private const long MaxMedicalFileSize = 20 * 1024 * 1024; // 20 MB

    private static readonly Dictionary<string, byte[][]> AllowedMagicBytes = new(StringComparer.OrdinalIgnoreCase)
    {
        { ".jpg", new[] { new byte[] { 0xFF, 0xD8, 0xFF } } },
        { ".jpeg", new[] { new byte[] { 0xFF, 0xD8, 0xFF } } },
        { ".png", new[] { new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A } } },
        { ".pdf", new[] { new byte[] { 0x25, 0x50, 0x44, 0x46 } } } // %PDF
    };

    public FileService(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    public async Task<string> SaveMedicalFileAsync(Stream fileStream, string originalFileName, CancellationToken cancellationToken = default)
    {
        if (fileStream == null) throw new ArgumentNullException(nameof(fileStream));
        if (string.IsNullOrWhiteSpace(originalFileName)) throw new DomainException("File name is required.");

        var ext = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (!AllowedMagicBytes.ContainsKey(ext))
        {
            throw new DomainException($"Invalid file type '{ext}'. Only JPG, PNG, and PDF files are allowed for medical attachments.");
        }

        // Validate file size if stream supports Length
        if (fileStream.CanSeek && fileStream.Length > MaxMedicalFileSize)
        {
            throw new DomainException("File size exceeds the 20MB limit.");
        }

        // Read and validate magic bytes
        var headerBuffer = new byte[16];
        var bytesRead = await fileStream.ReadAsync(headerBuffer, 0, headerBuffer.Length, cancellationToken);
        if (bytesRead < 3)
        {
            throw new DomainException("Invalid or corrupted file content.");
        }

        var validMagicBytes = AllowedMagicBytes[ext];
        bool matchesMagicBytes = validMagicBytes.Any(magic =>
            bytesRead >= magic.Length && headerBuffer.Take(magic.Length).SequenceEqual(magic));

        if (!matchesMagicBytes)
        {
            throw new DomainException("File content does not match its declared format (magic bytes mismatch).");
        }

        // Reset stream position if seekable
        if (fileStream.CanSeek)
        {
            fileStream.Position = 0;
        }

        // Store outside wwwroot
        var storagePath = Path.Combine(_environment.ContentRootPath, "Storage", "uploads", "visits");
        if (!Directory.Exists(storagePath))
        {
            Directory.CreateDirectory(storagePath);
        }

        // Clean random GUID filename to avoid leaking patient names in URLs/filenames
        var uniqueFileName = $"{Guid.NewGuid()}{ext}";
        var destinationFilePath = Path.Combine(storagePath, uniqueFileName);

        await using (var destinationStream = new FileStream(destinationFilePath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            if (!fileStream.CanSeek)
            {
                // Write header buffer first, then remaining stream
                await destinationStream.WriteAsync(headerBuffer, 0, bytesRead, cancellationToken);
            }
            await fileStream.CopyToAsync(destinationStream, cancellationToken);
        }

        return uniqueFileName;
    }

    public async Task<(Stream Stream, string ContentType, string FileName)> GetMedicalFileAsync(string fileIdentifier, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(fileIdentifier))
            throw new NotFoundException("MedicalFile", fileIdentifier ?? "");

        // Path traversal mitigation
        var fileName = Path.GetFileName(fileIdentifier.TrimStart('/', '\\'));
        var storagePath = Path.Combine(_environment.ContentRootPath, "Storage", "uploads", "visits", fileName);

        if (!File.Exists(storagePath))
        {
            // Fallback check in case of legacy file location
            var legacyPath = Path.Combine(_environment.WebRootPath ?? "", "uploads", "visits", fileName);
            if (File.Exists(legacyPath))
            {
                storagePath = legacyPath;
            }
            else
            {
                throw new NotFoundException("MedicalFile", fileIdentifier);
            }
        }

        var ext = Path.GetExtension(storagePath).ToLowerInvariant();
        var contentType = ext switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".pdf" => "application/pdf",
            _ => "application/octet-stream"
        };

        var stream = new FileStream(storagePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return (stream, contentType, fileName);
    }

    public void DeleteMedicalFile(string fileIdentifier)
    {
        if (string.IsNullOrWhiteSpace(fileIdentifier)) return;
        var fileName = Path.GetFileName(fileIdentifier.TrimStart('/', '\\'));
        var filePath = Path.Combine(_environment.ContentRootPath, "Storage", "uploads", "visits", fileName);
        if (File.Exists(filePath))
        {
            File.Delete(filePath);
        }
    }

    public async Task<string> SaveFileAsync(Stream fileStream, string fileName, string subDirectory, CancellationToken cancellationToken = default)
    {
        if (subDirectory == "visits")
        {
            return await SaveMedicalFileAsync(fileStream, fileName, cancellationToken);
        }

        if (fileStream == null) throw new ArgumentNullException(nameof(fileStream));

        var uploadPath = Path.Combine(_environment.WebRootPath, "uploads", subDirectory);
        if (!Directory.Exists(uploadPath))
        {
            Directory.CreateDirectory(uploadPath);
        }

        var uniqueFileName = $"{Guid.NewGuid()}_{Path.GetFileName(fileName)}";
        var filePath = Path.Combine(uploadPath, uniqueFileName);

        using (var stream = new FileStream(filePath, FileMode.Create))
        {
            await fileStream.CopyToAsync(stream, cancellationToken);
        }

        return $"/uploads/{subDirectory}/{uniqueFileName}";
    }

    public void DeleteFile(string filePath)
    {
        if (string.IsNullOrEmpty(filePath)) return;

        var relativePath = filePath.TrimStart('/');
        var physicalPath = Path.Combine(_environment.WebRootPath, relativePath);

        if (File.Exists(physicalPath))
        {
            File.Delete(physicalPath);
        }
    }
}
