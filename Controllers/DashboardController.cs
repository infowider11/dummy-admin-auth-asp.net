using AdminAuthAsp.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AdminAuthAsp.Controllers;

[Authorize(Roles = "Admin")]
public class DashboardController : Controller
{
    private readonly AppDbContext _db;

    public DashboardController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet("admin/dashboard")]
    public IActionResult Index()
    {
        ViewData["UserName"] = User.Identity?.Name ?? "Admin";
        return View();
    }

    [HttpGet("admin/users")]
    public async Task<IActionResult> Users()
    {
        var users = await _db.Users
            .OrderByDescending(u => u.CreatedAt)
            .ToListAsync();

        return View(users);
    }

    [HttpPost("admin/users/toggle-status/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleUserStatus(int id)
    {
        var user = await _db.Users.FindAsync(id);
        if (user is not null)
        {
            user.IsActive = !user.IsActive;
            user.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            var statusText = user.IsActive ? "activated" : "deactivated";
            TempData["SuccessMessage"] = $"User '{user.FullName}' has been {statusText}.";
        }

        return RedirectToAction(nameof(Users));
    }
}
