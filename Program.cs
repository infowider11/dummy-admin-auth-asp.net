using AdminAuthAsp.Data;
using AdminAuthAsp.Models;
using AdminAuthAsp.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QRCoder;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddScoped<EmailService>();
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/admin/login";
        options.LogoutPath = "/admin/logout";
        options.AccessDeniedPath = "/admin/login";
    });

var app = builder.Build();

// Seed dummy admin user if not present
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (!db.Admins.Any(a => a.Email == "admin@gmail.com"))
    {
        var hasher = new PasswordHasher<AdminUser>();
        var admin = new AdminUser
        {
            UserName = "admin",
            Email = "admin@gmail.com",
            EmailVerified = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        admin.PasswordHash = hasher.HashPassword(admin, "12345");

        db.Admins.Add(admin);
        db.SaveChanges();
    }

    // Backfill ProductCode for any existing products without one
    var productsWithoutCode = db.Products
        .Where(p => string.IsNullOrEmpty(p.ProductCode))
        .ToList();

    if (productsWithoutCode.Count > 0)
    {
        foreach (var product in productsWithoutCode)
        {
            product.ProductCode = $"PRD-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        }
        db.SaveChanges();
    }

    // Backfill QrCodePath for any existing products without one
    var productsWithoutQr = db.Products
        .Where(p => string.IsNullOrEmpty(p.QrCodePath))
        .ToList();

    if (productsWithoutQr.Count > 0)
    {
        var qrFolder = Path.Combine(app.Environment.WebRootPath, "uploads", "qrcodes");
        Directory.CreateDirectory(qrFolder);

        using var qrGenerator = new QRCodeGenerator();
        foreach (var product in productsWithoutQr)
        {
            var productUrl = $"https://localhost:7109/product/{product.Id}";
            using var qrCodeData = qrGenerator.CreateQrCode(productUrl, QRCodeGenerator.ECCLevel.Q);
            var qrCode = new PngByteQRCode(qrCodeData);
            var qrBytes = qrCode.GetGraphic(10);

            var fileName = $"{product.ProductCode}.png";
            var filePath = Path.Combine(qrFolder, fileName);
            File.WriteAllBytes(filePath, qrBytes);

            product.QrCodePath = $"/uploads/qrcodes/{fileName}";
        }
        db.SaveChanges();
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
