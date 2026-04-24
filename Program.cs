using DigiSign.Application.Interfaces;
using DigiSign.Infrastructure.Data;
using DigiSign.Infrastructure.Repositories;
using DigiSign.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ── Database ─────────────────────────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sql => sql.EnableRetryOnFailure(maxRetryCount: 3)));

// ── Repositories ─────────────────────────────────────────────────────────────
builder.Services.AddScoped<ISignerRepository, SignerRepository>();
builder.Services.AddScoped<ISigningTemplateRepository, SigningTemplateRepository>();

// ── Domain Services ───────────────────────────────────────────────────────────
builder.Services.AddScoped<ICertificateService, CertificateService>();
builder.Services.AddScoped<IPdfService, PdfService>();

// ── Blazor ────────────────────────────────────────────────────────────────────
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

// ── Middleware ────────────────────────────────────────────────────────────────
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAntiforgery();

app.MapRazorComponents<DigiSign.Components.App>()
   .AddInteractiveServerRenderMode();

// ── Auto-migrate on startup (dev convenience) ─────────────────────────────────
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
}

app.Run();
