using ModaFacil.Infrastructure.Storage;

namespace ModaFacil.Tests.Catalog;

public class ImageFileValidatorTests
{
    private static readonly byte[] ValidJpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01];
    private static readonly byte[] ValidPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];
    private static readonly byte[] ValidWebp = [0x52, 0x49, 0x46, 0x46, 0x24, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50];

    [Theory]
    [InlineData("foto.jpg", "image/jpeg")]
    [InlineData("foto.jpeg", "image/jpeg")]
    public void Accepts_valid_jpeg(string fileName, string contentType)
    {
        var result = ImageFileValidator.Validate(fileName, contentType, ValidJpeg);
        Assert.True(result.IsValid);
        Assert.Equal("image/jpeg", result.ContentType);
        Assert.Equal(".jpg", result.Extension);
    }

    [Fact]
    public void Accepts_valid_png()
    {
        var result = ImageFileValidator.Validate("foto.png", "image/png", ValidPng);
        Assert.True(result.IsValid);
        Assert.Equal(".png", result.Extension);
    }

    [Fact]
    public void Accepts_valid_webp()
    {
        var result = ImageFileValidator.Validate("foto.webp", "image/webp", ValidWebp);
        Assert.True(result.IsValid);
        Assert.Equal(".webp", result.Extension);
    }

    [Fact]
    public void Rejects_mismatched_extension_mime_and_magic_bytes()
    {
        Assert.False(ImageFileValidator.Validate("foto.jpg", "image/jpeg", ValidPng).IsValid);
        Assert.False(ImageFileValidator.Validate("foto.png", "image/jpeg", ValidPng).IsValid);
        Assert.False(ImageFileValidator.Validate("script.exe", "application/octet-stream", ValidPng).IsValid);
        Assert.False(ImageFileValidator.Validate("texto.png", "image/png", "not an image!"u8.ToArray()).IsValid);
    }

    [Fact]
    public void Rejects_file_larger_than_eight_megabytes()
    {
        var oversized = new byte[ImageFileValidator.MaxSizeBytes + 1];
        ValidPng.CopyTo(oversized, 0);

        Assert.False(ImageFileValidator.Validate("grande.png", "image/png", oversized).IsValid);
    }
}
