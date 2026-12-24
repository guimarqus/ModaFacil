using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http.Features;
using ModaFacil.Accounts;
using ModaFacil.Catalog;
using ModaFacil.Conversations;
using ModaFacil.Infrastructure.Email;
using ModaFacil.Infrastructure.Persistence;
using ModaFacil.Infrastructure.Storage;
using ModaFacil.Payments;
using ModaFacil.Sales;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("ModaFacil");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Configure ConnectionStrings:ModaFacil fora do repositório.");

builder.Services.AddDbContext<ModaFacilDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedEmail = true;
    options.Password.RequiredLength = 12;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;
}).AddEntityFrameworkStores<ModaFacilDbContext>().AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});
builder.Services.AddAntiforgery(options => options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
    ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always);
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = 9 * 1024 * 1024);
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("AdminOnly", policy => policy.RequireRole(AccountRoles.Admin))
    .AddPolicy("CustomerVerified", policy => policy.Requirements.Add(new CustomerVerifiedRequirement()));
builder.Services.AddScoped<IAuthorizationHandler, CustomerVerifiedHandler>();
builder.Services.Configure<ModaFacil.Sales.StoreOptions>(builder.Configuration.GetSection(ModaFacil.Sales.StoreOptions.SectionName));
builder.Services.AddScoped<EmailVerificationService>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<ConversationService>();
builder.Services.AddScoped<OfferService>();
builder.Services.AddScoped<ReservationService>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddScoped<SaleCompletionService>();
builder.Services.AddScoped<SaleAftercareService>();
builder.Services.AddSignalR();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddRazorPages();
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddSingleton<IVerificationEmailSender, LocalVerificationEmailSender>();
    builder.Services.AddSingleton<IProductImageStorage, LocalProductImageStorage>();
}
else if (!builder.Environment.IsEnvironment("Testing"))
    throw new InvalidOperationException("Configure um provedor de e-mail e armazenamento de produção antes de iniciar o ModaFácil.");

builder.Services.AddOpenApi();

var app = builder.Build();

if (args.Contains("--bootstrap-admin", StringComparer.Ordinal))
{
    await AdminBootstrap.RunAsync(app.Services);
        await CatalogSeed.SeedCategoriesAsync(app.Services);
    return;
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseStaticFiles();
if (!app.Environment.IsDevelopment())
    app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/catalog/images/{id:guid}", async (Guid id, CatalogService catalog, CancellationToken ct) =>
{
    var image = await catalog.OpenPublicImageAsync(id, ct);
    return image is null ? Results.NotFound() : Results.Stream(image.Value.Stream, image.Value.ContentType);
});
app.MapGet("/admin/catalog/images/{id:guid}", async (Guid id, CatalogService catalog, CancellationToken ct) =>
{
    var image = await catalog.OpenAdminImageAsync(id, ct);
    return image is null ? Results.NotFound() : Results.Stream(image.Value.Stream, image.Value.ContentType);
}).RequireAuthorization("AdminOnly");
app.MapHub<ChatHub>("/hubs/chat");
app.MapRazorPages();

app.Run();
