namespace ModaFacil.Infrastructure.Storage;

public sealed class LocalProductImageStorage : IProductImageStorage
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ModaFacil", "ProductImages");

    public async Task<string> SaveAsync(Stream content, string extension, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_root);
        var key = $"{Guid.NewGuid():N}{extension}";
        var path = Path.Combine(_root, key);
        await using var file = File.Create(path);
        await content.CopyToAsync(file, cancellationToken);
        return key;
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        var path = ResolveSafePath(storageKey);
        if (path is null || !File.Exists(path))
            return Task.FromResult<Stream?>(null);
        Stream stream = File.OpenRead(path);
        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        var path = ResolveSafePath(storageKey);
        if (path is not null && File.Exists(path))
            File.Delete(path);
        return Task.CompletedTask;
    }

    private string? ResolveSafePath(string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey) || Path.GetFileName(storageKey) != storageKey)
            return null;
        return Path.Combine(_root, storageKey);
    }
}
