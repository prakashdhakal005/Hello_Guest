using System.Text.RegularExpressions;
using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Domain.Common;
using Microsoft.Extensions.Configuration;

namespace HelloGuest.Infrastructure.Services;

public sealed partial class LocalLogoStorageService : ILogoStorageService
{
    private const int MaxLogoBytes = 2 * 1024 * 1024;
    private static readonly Regex SafeFileNameRegex = SafeFileNamePattern();
    private readonly string _logosRoot;

    public LocalLogoStorageService(IConfiguration configuration)
    {
        var configuredRoot = configuration["Storage:UploadsRoot"];
        var baseDir = string.IsNullOrWhiteSpace(configuredRoot)
            ? Path.Combine(Directory.GetCurrentDirectory(), "uploads")
            : configuredRoot;
        _logosRoot = Path.GetFullPath(Path.Combine(baseDir, "logos"));
    }

    public async Task<string> SaveRestaurantLogoAsync(
        Guid restaurantId,
        Stream fileStream,
        string originalFileName,
        CancellationToken ct)
    {
        using var ms = new MemoryStream();
        await fileStream.CopyToAsync(ms, ct);
        if (ms.Length == 0)
        {
            throw new DomainException("EMPTY_FILE", "Logo file cannot be empty.", 400);
        }

        if (ms.Length > MaxLogoBytes)
        {
            throw new DomainException("FILE_TOO_LARGE", "Restaurant logo must be 2 MB or smaller.", 400);
        }

        var bytes = ms.ToArray();
        var ext = DetectSafeImageExtension(bytes, originalFileName)
            ?? throw new DomainException("INVALID_IMAGE_FORMAT", "Only valid PNG, JPG, or WebP images are allowed.", 400);

        var tenantDir = Path.Combine(_logosRoot, restaurantId.ToString("N"));
        Directory.CreateDirectory(tenantDir);

        // Clean up older logo files for this tenant to prevent unbounded disk growth
        foreach (var existingFile in Directory.EnumerateFiles(tenantDir))
        {
            try { File.Delete(existingFile); } catch { }
        }

        var fileName = $"{Guid.NewGuid():N}{ext}";
        var destPath = Path.Combine(tenantDir, fileName);
        await File.WriteAllBytesAsync(destPath, bytes, ct);

        return $"/api/uploads/logos/{restaurantId:D}/{fileName}";
    }

    public Task<(Stream Stream, string ContentType)?> OpenLogoAsync(Guid restaurantId, string fileName, CancellationToken ct)
    {
        if (!SafeFileNameRegex.IsMatch(fileName))
        {
            return Task.FromResult<(Stream, string)?>(null);
        }

        var tenantDir = Path.Combine(_logosRoot, restaurantId.ToString("N"));
        var fullPath = Path.GetFullPath(Path.Combine(tenantDir, fileName));
        if (!fullPath.StartsWith(tenantDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(fullPath))
        {
            return Task.FromResult<(Stream, string)?>(null);
        }

        var contentType = Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            _ => "application/octet-stream"
        };

        Stream stream = File.OpenRead(fullPath);
        return Task.FromResult<(Stream, string)?>((stream, contentType));
    }

    private static string? DetectSafeImageExtension(byte[] bytes, string originalFileName)
    {
        var ext = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (ext is not (".png" or ".jpg" or ".jpeg" or ".webp"))
        {
            return null;
        }

        // PNG magic bytes: 89 50 4E 47 0D 0A 1A 0A
        if (bytes.Length >= 8 &&
            bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47 &&
            bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A)
        {
            return ".png";
        }

        // JPEG magic bytes: FF D8 FF
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            return ext == ".jpeg" ? ".jpeg" : ".jpg";
        }

        // WebP magic bytes: RIFF....WEBP
        if (bytes.Length >= 12 &&
            bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F' &&
            bytes[8] == 'W' && bytes[9] == 'E' && bytes[10] == 'B' && bytes[11] == 'P')
        {
            return ".webp";
        }

        return null;
    }

    [GeneratedRegex("^[a-f0-9]{32}\\.(png|jpg|jpeg|webp)$", RegexOptions.IgnoreCase)]
    private static partial Regex SafeFileNamePattern();
}
