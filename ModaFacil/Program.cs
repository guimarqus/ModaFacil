using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ModaFacil.Accounts;
using ModaFacil.Infrastructure.Email;
using ModaFacil.Infrastructure.Persistence;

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
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("AdminOnly", policy => policy.RequireRole(AccountRoles.Admin))
    .AddPolicy("CustomerVerified", policy => policy.Requirements.Add(new CustomerVerifiedRequirement()));
builder.Services.AddScoped<IAuthorizationHandler, CustomerVerifiedHandler>();
builder.Services.AddScoped<EmailVerificationService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddRazorPages();
if (builder.Environment.IsDevelopment())
    builder.Services.AddSingleton<IVerificationEmailSender, LocalVerificationEmailSender>();
else if (!builder.Environment.IsEnvironment("Testing"))
    throw new InvalidOperationException("Configure um provedor de e-mail de produção antes de iniciar o ModaFácil.");

builder.Services.AddOpenApi();

var app = builder.Build();

if (args.Contains("--bootstrap-admin", StringComparer.Ordinal))
{
    await AdminBootstrap.RunAsync(app.Services);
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
app.MapRazorPages();

app.Run();
