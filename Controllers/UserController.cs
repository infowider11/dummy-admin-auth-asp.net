using System.Security.Claims;
using System.Security.Cryptography;
using AdminAuthAsp.Data;
using AdminAuthAsp.Models;
using AdminAuthAsp.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AdminAuthAsp.Controllers;

public class UserController : Controller
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly EmailService _emailService;
    private readonly ILogger<UserController> _logger;

    public UserController(AppDbContext db, IWebHostEnvironment env, EmailService emailService, ILogger<UserController> logger)
    {
        _db = db;
        _env = env;
        _emailService = emailService;
        _logger = logger;
    }

    // GET: / and /login
    [HttpGet("")]
    [HttpGet("login")]
    public IActionResult Login()
    {
        return View(new LoginViewModel());
    }

    // POST: /login
    [HttpPost("login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var email = model.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email);

        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View(model);
        }

        var hasher = new PasswordHasher<User>();
        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, model.Password);

        if (result == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View(model);
        }

        if (!user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "Your account has been deactivated. Please contact the administrator.");
            return View(model);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, "User"),
            new("ProfileImage", user.ProfileImagePath ?? string.Empty)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        var authProperties = new AuthenticationProperties
        {
            IsPersistent = model.RememberMe
        };

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            authProperties);

        return RedirectToAction("Dashboard", "User");
    }

    // GET: /dashboard
    [Authorize]
    [HttpGet("dashboard")]
    public IActionResult Dashboard()
    {
        ViewData["UserName"] = User.Identity?.Name ?? "User";
        return View();
    }

    // GET: /profile
    [Authorize]
    [HttpGet("profile")]
    public async Task<IActionResult> Profile()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return RedirectToAction("Login", "User");
        }

        var user = await _db.Users.FindAsync(userId);
        if (user is null)
        {
            return RedirectToAction("Login", "User");
        }

        var model = new ProfileViewModel
        {
            FullName = user.FullName,
            Email = user.Email,
            ContactNumber = user.ContactNumber,
            ExistingProfileImagePath = user.ProfileImagePath
        };

        return View(model);
    }

    // POST: /profile
    [Authorize]
    [HttpPost("profile")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return RedirectToAction("Login", "User");
        }

        var user = await _db.Users.FindAsync(userId);
        if (user is null)
        {
            return RedirectToAction("Login", "User");
        }

        model.Email = user.Email;
        model.ExistingProfileImagePath = user.ProfileImagePath;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (model.ProfileImage is not null && model.ProfileImage.Length > 0)
        {
            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };
            var extension = Path.GetExtension(model.ProfileImage.FileName).ToLowerInvariant();
            if (!allowedExtensions.Contains(extension))
            {
                ModelState.AddModelError(nameof(model.ProfileImage), "Only .jpg, .jpeg, .png, and .webp images are allowed.");
                return View(model);
            }

            var uploadsFolder = Path.Combine(_env.WebRootPath, "uploads", "profiles");
            Directory.CreateDirectory(uploadsFolder);

            var fileName = $"user_{user.Id}_{Guid.NewGuid():N}{extension}";
            var filePath = Path.Combine(uploadsFolder, fileName);

            await using var stream = new FileStream(filePath, FileMode.Create);
            await model.ProfileImage.CopyToAsync(stream);

            user.ProfileImagePath = $"/uploads/profiles/{fileName}";
            model.ExistingProfileImagePath = user.ProfileImagePath;
        }

        user.FullName = model.FullName.Trim();
        user.ContactNumber = string.IsNullOrWhiteSpace(model.ContactNumber) ? null : model.ContactNumber.Trim();

        if (!string.IsNullOrEmpty(model.NewPassword))
        {
            var hasher = new PasswordHasher<User>();
            user.PasswordHash = hasher.HashPassword(user, model.NewPassword);
        }

        user.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        // Refresh cookie claims so header reflects updated name & profile image
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, "User"),
            new("ProfileImage", user.ProfileImagePath ?? string.Empty)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));

        ViewData["SuccessMessage"] = "Profile updated successfully.";
        return View(model);
    }

    // POST: /logout
    [HttpPost("logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Login", "User");
    }

    // GET: /forgot-password
    [HttpGet("forgot-password")]
    public IActionResult ForgotPassword()
    {
        return View(new ForgotPasswordViewModel());
    }

    // POST: /forgot-password
    [HttpPost("forgot-password")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var email = model.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email);

        if (user is null)
        {
            _logger.LogWarning("ForgotPassword: No user found in Users table with email {Email}", email);
        }
        else
        {
            user.ResetPasswordToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            user.ResetPasswordTokenExpiry = DateTime.UtcNow.AddHours(1);
            user.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            var resetLink = Url.Action(
                "ResetPassword",
                "User",
                new { token = user.ResetPasswordToken, email = user.Email },
                Request.Scheme);

            _logger.LogInformation("ForgotPassword: Sending reset email to {Email} with link {ResetLink}", user.Email, resetLink);

            if (!string.IsNullOrEmpty(resetLink))
            {
                await _emailService.SendPasswordResetEmailAsync(user.Email, resetLink);
                _logger.LogInformation("ForgotPassword: Email sent successfully to {Email}", user.Email);
            }
        }

        ViewData["SuccessMessage"] = "If an account with that email exists, a password reset link has been sent.";
        return View(new ForgotPasswordViewModel());
    }

    // GET: /reset-password
    [HttpGet("reset-password")]
    public IActionResult ResetPassword(string? token, string? email)
    {
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(email))
        {
            return RedirectToAction("Login", "User");
        }

        return View(new ResetPasswordViewModel
        {
            Token = token,
            Email = email
        });
    }

    // POST: /reset-password
    [HttpPost("reset-password")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var email = model.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email);

        if (user is null ||
            user.ResetPasswordToken != model.Token ||
            user.ResetPasswordTokenExpiry is null ||
            user.ResetPasswordTokenExpiry <= DateTime.UtcNow)
        {
            ModelState.AddModelError(string.Empty, "Invalid or expired password reset link.");
            return View(model);
        }

        var hasher = new PasswordHasher<User>();
        user.PasswordHash = hasher.HashPassword(user, model.NewPassword);
        user.ResetPasswordToken = null;
        user.ResetPasswordTokenExpiry = null;
        user.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        ViewData["SuccessMessage"] = "Your password has been reset successfully. You can now sign in.";
        return View(model);
    }

    // GET: /register
    [HttpGet("register")]
    public IActionResult Register()
    {
        return View(new RegisterViewModel());
    }

    // POST: /register
    [HttpPost("register")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var email = model.Email.Trim().ToLowerInvariant();
        var exists = await _db.Users.AnyAsync(u => u.Email.ToLower() == email);
        if (exists)
        {
            ModelState.AddModelError(nameof(model.Email), "An account with this email already exists.");
            return View(model);
        }

        var hasher = new PasswordHasher<User>();
        var user = new User
        {
            FullName = model.FullName.Trim(),
            Email = email,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        user.PasswordHash = hasher.HashPassword(user, model.Password);

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        ViewData["SuccessMessage"] = "Registration successful! Your account has been created.";
        return View(new RegisterViewModel());
    }
}
