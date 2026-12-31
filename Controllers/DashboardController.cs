using System.Security.Claims;
using AdminAuthAsp.Data;
using AdminAuthAsp.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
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

    [HttpGet("admin/settings")]
    public async Task<IActionResult> Settings()
    {
        var adminIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        int.TryParse(adminIdClaim, out var adminId);
        var admin = await _db.Admins.FindAsync(adminId);

        ViewData["TimeZoneId"] = admin?.TimeZoneId ?? "UTC";
        ViewData["TimeZones"] = TimeZoneHelper.GetTimeZoneList();
        return View();
    }

    [HttpPost("admin/settings")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Settings(string timeZoneId)
    {
        var adminIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(adminIdClaim, out var adminId))
        {
            var admin = await _db.Admins.FindAsync(adminId);
            if (admin is not null)
            {
                admin.TimeZoneId = string.IsNullOrWhiteSpace(timeZoneId) ? "UTC" : timeZoneId;
                admin.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();

                var claims = new List<Claim>
                {
                    new(ClaimTypes.NameIdentifier, admin.Id.ToString()),
                    new(ClaimTypes.Name, admin.UserName),
                    new(ClaimTypes.Email, admin.Email),
                    new(ClaimTypes.Role, "Admin"),
                    new("TimeZoneId", admin.TimeZoneId)
                };
                var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                await HttpContext.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(identity));

                TempData["SuccessMessage"] = "Time zone updated successfully.";
            }
        }

        return RedirectToAction(nameof(Settings));
    }
}
