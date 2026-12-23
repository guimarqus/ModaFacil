namespace ModaFacil.Infrastructure.Storage;

public readonly record struct ImageValidationResult(bool IsValid, string? ContentType, string? Extension, string? Error)
{
    public static ImageValidationResult Fail(string error) => new(false, null, null, error);
    public static ImageValidationResult Ok(string contentType, string extension) => new(true, contentType, extension, null);
}

public static class ImageFileValidator
{
    public const int MaxImagesPerProduct = 8;
    public const long MaxSizeBytes = 8 * 1024 * 1024;

    private static ReadOnlySpan<byte> JpegSignature => [0xFF, 0xD8, 0xFF];
    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static ImageValidationResult Validate(string fileName, string contentType, ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty)
            return ImageValidationResult.Fail("O arquivo está vazio.");
        if (bytes.Length > MaxSizeBytes)
            return ImageValidationResult.Fail("A imagem excede o limite de 8 MB.");

        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        var mime = (contentType ?? string.Empty).Trim().ToLowerInvariant();

        if (ext is ".jpg" or ".jpeg")
        {
            if (mime != "image/jpeg" || !bytes.StartsWith(JpegSignature))
                return ImageValidationResult.Fail("O arquivo não corresponde a uma imagem JPEG válida.");
            return ImageValidationResult.Ok("image/jpeg", ".jpg");
        }

        if (ext == ".png")
        {
            if (mime != "image/png" || !bytes.StartsWith(PngSignature))
                return ImageValidationResult.Fail("O arquivo não corresponde a uma imagem PNG válida.");
            return ImageValidationResult.Ok("image/png", ".png");
        }

        if (ext == ".webp")
        {
            var isWebp = bytes.Length >= 12
                && bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F'
                && bytes[8] == 'W' && bytes[9] == 'E' && bytes[10] == 'B' && bytes[11] == 'P';
            if (mime != "image/webp" || !isWebp)
                return ImageValidationResult.Fail("O arquivo não corresponde a uma imagem WebP válida.");
            return ImageValidationResult.Ok("image/webp", ".webp");
        }

        return ImageValidationResult.Fail("Formato não suportado. Envie JPEG, PNG ou WebP.");
    }
}
