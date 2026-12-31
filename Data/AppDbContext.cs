using AdminAuthAsp.Models;
using Microsoft.EntityFrameworkCore;

namespace AdminAuthAsp.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<AdminUser> Admins => Set<AdminUser>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Quotation> Quotations => Set<Quotation>();
    public DbSet<QuotationStatus> QuotationStatuses => Set<QuotationStatus>();
    public DbSet<QuotationProduct> QuotationProducts => Set<QuotationProduct>();
    public DbSet<Notification> Notifications => Set<Notification>();
}
