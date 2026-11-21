using System.Text.Json;
using PackageSortingDemo.Batches;
using SkiaSharp;

namespace PackageSortingDemo.Intake;

internal sealed class BatchIntake(IWebHostEnvironment environment)
{
    private const int MaxPhotoBytes = 2 * 1024 * 1024;
    private readonly Dictionary<string, string> _notes = LoadNotes(environment.ContentRootPath);

    public async Task<BatchItem> ReadAsync(IFormFile file, int fileIndex, CancellationToken cancellationToken)
    {
        var name = Path.GetFileName(file.FileName);
        var packageId = Path.GetFileNameWithoutExtension(name);
        _notes.TryGetValue(packageId, out var note);

        BatchItem Rejected(string reason) => new(fileIndex, name, packageId, note, null, null, reason);

        if (string.IsNullOrWhiteSpace(note))
            return Rejected("The package ID has no matching warehouse note.");

        if (file.Length is <= 0 or > MaxPhotoBytes)
            return Rejected("Use a non-empty photo up to 2 MiB.");

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();

        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        if (codec is null)
            return Rejected("The photo could not be decoded as PNG or JPEG.");

        var format = codec.EncodedFormat switch
        {
            SKEncodedImageFormat.Png => "png",
            SKEncodedImageFormat.Jpeg => "jpeg",
            _ => null
        };
        if (format is null || codec.FrameCount > 1)
            return Rejected("Use a still PNG or JPEG photo.");

        var info = codec.Info;
        if (info.Width is < 280 or > 1568 || info.Height is < 280 or > 1568)
            return Rejected("Each image dimension must be between 280 and 1568 pixels.");

        using var bitmap = new SKBitmap(new SKImageInfo(info.Width, info.Height));
        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success)
            return Rejected("The photo could not be decoded as PNG or JPEG.");

        return new BatchItem(fileIndex, name, packageId, note, bytes, format, null);
    }

    private static Dictionary<string, string> LoadNotes(string contentRoot)
    {
        var json = File.ReadAllText(Path.Combine(contentRoot, "Data", "packages.json"));
        var notes = JsonSerializer.Deserialize<Dictionary<string, string>>(json)
            ?? throw new InvalidDataException("The warehouse manifest must contain package IDs and notes.");
        return new Dictionary<string, string>(notes, StringComparer.OrdinalIgnoreCase);
    }
}
