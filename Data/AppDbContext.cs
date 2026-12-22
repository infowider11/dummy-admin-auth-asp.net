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
}
