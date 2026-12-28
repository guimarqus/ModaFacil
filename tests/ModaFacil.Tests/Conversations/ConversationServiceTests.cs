using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.AspNetCore.SignalR;
using ModaFacil.Accounts;
using ModaFacil.Catalog;
using ModaFacil.Conversations;
using ModaFacil.Infrastructure.Persistence;

namespace ModaFacil.Tests.Conversations;

public class ConversationServiceTests
{
    private static readonly byte[] ValidPng =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];

    [Fact]
    public async Task Customer_opens_or_reuses_conversation_only_for_published_product()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var conversations = scope.ServiceProvider.GetRequiredService<ConversationService>();

        var category = await catalog.CreateCategoryAsync("Vestidos", CancellationToken.None);
        var pub = await catalog.CreateProductAsync(new CreateProductRequest(
            "Vestido", "Desc", "Marca", category.Id, ProductCondition.Excelente, 100m, "admin-1"), CancellationToken.None);
        await catalog.AddVariantAsync(pub.Id, "M", "Preto", 1, CancellationToken.None);
        await catalog.UploadImageAsync(pub.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(pub.Id, ProductStatus.Published, CancellationToken.None);

        var draft = await catalog.CreateProductAsync(new CreateProductRequest(
            "Rascunho", "Desc", "Marca", category.Id, ProductCondition.Bom, 50m, "admin-1"), CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => conversations.GetOrCreateAsync(draft.Id, "cust-1", CancellationToken.None));

        var first = await conversations.GetOrCreateAsync(pub.Id, "cust-1", CancellationToken.None);
        var second = await conversations.GetOrCreateAsync(pub.Id, "cust-1", CancellationToken.None);

        Assert.Equal(first.Id, second.Id);
    }

    [Fact]
    public async Task Only_participant_or_admin_can_read_and_send_messages()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var conversations = scope.ServiceProvider.GetRequiredService<ConversationService>();

        var category = await catalog.CreateCategoryAsync("Blusas", CancellationToken.None);
        var product = await catalog.CreateProductAsync(new CreateProductRequest(
            "Blusa", "Desc", "Marca", category.Id, ProductCondition.Excelente, 80m, "admin-1"), CancellationToken.None);
        await catalog.AddVariantAsync(product.Id, "P", "Branco", 2, CancellationToken.None);
        await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);

        var conv = await conversations.GetOrCreateAsync(product.Id, "cust-1", CancellationToken.None);

        var msg1 = await conversations.SendMessageAsync(conv.Id, "cust-1", isAdmin: false, "Olá, tem desconto?", CancellationToken.None);
        var msg2 = await conversations.SendMessageAsync(conv.Id, "admin-1", isAdmin: true, "Olá! Qual sua oferta?", CancellationToken.None);

        Assert.Equal("Olá, tem desconto?", msg1.Body);
        Assert.Equal("Olá! Qual sua oferta?", msg2.Body);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => conversations.SendMessageAsync(conv.Id, "cust-2", isAdmin: false, "Intruso", CancellationToken.None));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => conversations.GetMessagesAsync(conv.Id, "cust-2", isAdmin: false, CancellationToken.None));

        var history = await conversations.GetMessagesAsync(conv.Id, "cust-1", isAdmin: false, CancellationToken.None);
        Assert.Equal(2, history.Count);
    }

    [Fact]
    public async Task Rejects_empty_and_oversized_messages()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var conversations = scope.ServiceProvider.GetRequiredService<ConversationService>();

        var category = await catalog.CreateCategoryAsync("Saias", CancellationToken.None);
        var product = await catalog.CreateProductAsync(new CreateProductRequest(
            "Saia", "Desc", "Marca", category.Id, ProductCondition.Excelente, 70m, "admin-1"), CancellationToken.None);
        await catalog.AddVariantAsync(product.Id, "M", "Azul", 1, CancellationToken.None);
        await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);

        var conv = await conversations.GetOrCreateAsync(product.Id, "cust-1", CancellationToken.None);

        await Assert.ThrowsAsync<ArgumentException>(
            () => conversations.SendMessageAsync(conv.Id, "cust-1", isAdmin: false, "   ", CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(
            () => conversations.SendMessageAsync(conv.Id, "cust-1", isAdmin: false, new string('a', 2001), CancellationToken.None));
    }

    [Fact]
    public async Task Broadcast_failure_does_not_fail_a_persisted_message()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var category = await catalog.CreateCategoryAsync("Blusas", CancellationToken.None);
        var product = await catalog.CreateProductAsync(new CreateProductRequest(
            "Blusa", "Desc", "Marca", category.Id, ProductCondition.Excelente, 80m, "admin-1"), CancellationToken.None);
        await catalog.AddVariantAsync(product.Id, "P", "Branco", 1, CancellationToken.None);
        await catalog.UploadImageAsync(product.Id, "a.png", "image/png", new MemoryStream(ValidPng), CancellationToken.None);
        await catalog.SetProductStatusAsync(product.Id, ProductStatus.Published, CancellationToken.None);
        var normal = scope.ServiceProvider.GetRequiredService<ConversationService>();
        var conversation = await normal.GetOrCreateAsync(product.Id, "cust-1", CancellationToken.None);
        var service = new ConversationService(
            scope.ServiceProvider.GetRequiredService<ModaFacilDbContext>(),
            new FailingHubContext(), factory.Clock, NullLogger<ConversationService>.Instance);

        var message = await service.SendMessageAsync(conversation.Id, "cust-1", false, "Oi", CancellationToken.None);

        Assert.Equal("Oi", message.Body);
        Assert.Single(await normal.GetMessagesAsync(conversation.Id, "cust-1", false, CancellationToken.None));
    }

    private sealed class FailingHubContext : IHubContext<ChatHub>
    {
        public IHubClients Clients { get; } = new FailingHubClients();
        public IGroupManager Groups => null!;
    }

    private sealed class FailingHubClients : IHubClients
    {
        private static readonly IClientProxy Proxy = new FailingClientProxy();
        public IClientProxy All => Proxy;
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => Proxy;
        public IClientProxy Client(string connectionId) => Proxy;
        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => Proxy;
        public IClientProxy Group(string groupName) => Proxy;
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => Proxy;
        public IClientProxy Groups(IReadOnlyList<string> groupNames) => Proxy;
        public IClientProxy User(string userId) => Proxy;
        public IClientProxy Users(IReadOnlyList<string> userIds) => Proxy;
    }

    private sealed class FailingClientProxy : IClientProxy
    {
        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
            => throw new IOException("SignalR indisponivel");
    }
}
