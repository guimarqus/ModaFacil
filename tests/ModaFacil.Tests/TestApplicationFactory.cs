using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using ModaFacil.Accounts;
using ModaFacil.Infrastructure.Email;
using ModaFacil.Infrastructure.Persistence;
using ModaFacil.Infrastructure.Storage;

namespace ModaFacil.Tests;

public sealed class TestApplicationFactory : WebApplicationFactory<Program>
{
    public FakeVerificationEmailSender Email { get; } = new();
    public FakeProductImageStorage Images { get; } = new();
    public AdjustableTimeProvider Clock { get; } = new();
    private readonly string _databaseName = Guid.NewGuid().ToString("N");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.UseSetting("ConnectionStrings:ModaFacil", "Host=localhost;Database=modafacil_test");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<ModaFacilDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ModaFacilDbContext>>();
            services.AddDbContext<ModaFacilDbContext>(options => options.UseInMemoryDatabase(_databaseName));
            services.RemoveAll<IVerificationEmailSender>();
            services.AddSingleton<IVerificationEmailSender>(Email);
            services.RemoveAll<IProductImageStorage>();
            services.AddSingleton<IProductImageStorage>(Images);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }

    protected override Microsoft.Extensions.Hosting.IHost CreateHost(Microsoft.Extensions.Hosting.IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ModaFacilDbContext>();
        db.Database.EnsureCreated();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { AccountRoles.Customer, AccountRoles.Admin })
            roles.CreateAsync(new IdentityRole(role)).GetAwaiter().GetResult();
        return host;
    }
}

public sealed class FakeVerificationEmailSender : IVerificationEmailSender
{
    public List<(string Email, string Code)> Sent { get; } = [];
    public bool FailNext { get; set; }

    public Task SendCodeAsync(string email, string code, CancellationToken cancellationToken)
    {
        if (FailNext)
        {
            FailNext = false;
            throw new IOException("Falha simulada de entrega.");
        }
        Sent.Add((email, code));
        return Task.CompletedTask;
    }
}

public sealed class FakeProductImageStorage : IProductImageStorage
{
    public Dictionary<string, byte[]> Objects { get; } = [];

    public async Task<string> SaveAsync(Stream content, string extension, CancellationToken cancellationToken)
    {
        var key = $"{Guid.NewGuid():N}{extension}";
        using var ms = new MemoryStream();
        await content.CopyToAsync(ms, cancellationToken);
        Objects[key] = ms.ToArray();
        return key;
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        if (!Objects.TryGetValue(storageKey, out var bytes))
            return Task.FromResult<Stream?>(null);
        return Task.FromResult<Stream?>(new MemoryStream(bytes, writable: false));
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        Objects.Remove(storageKey);
        return Task.CompletedTask;
    }
}

public sealed class AdjustableTimeProvider : TimeProvider
{
    private DateTimeOffset _now = DateTimeOffset.UtcNow;
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan duration) => _now = _now.Add(duration);
}
