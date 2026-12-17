using AdminAuthAsp.Data;
using AdminAuthAsp.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AdminAuthAsp.Controllers;

public class AuthController : Controller
{
    private readonly AppDbContext _db;

    public AuthController(AppDbContext db)
    {
        _db = db;
    }

    // GET: /admin/login
    [HttpGet("admin/login")]
    public IActionResult Login()
    {
        return View(new LoginViewModel());
    }

    // POST: /admin/login
    [HttpPost("admin/login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var admin = await _db.Admins
            .FirstOrDefaultAsync(a => a.Email == model.Email.Trim());

        if (admin is null)
        {
            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View(model);
        }

        var hasher = new PasswordHasher<AdminUser>();
        var result = hasher.VerifyHashedPassword(admin, admin.PasswordHash, model.Password);

        if (result == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View(model);
        }

        if (!admin.EmailVerified)
        {
            ModelState.AddModelError(string.Empty, "Your email address is not verified.");
            return View(model);
        }

        ViewData["SuccessMessage"] = "Login successful! In the next phase, we will redirect to the dashboard page.";
        return View(model);
    }
}
