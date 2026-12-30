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

    public UserController(
        AppDbContext db,
        IWebHostEnvironment env,
        EmailService emailService,
        ILogger<UserController> logger)
    {
        _db = db;
        _env = env;
        _emailService = emailService;
        _logger = logger;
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
            ContactNumber = model.ContactNumber.Trim(),
            IsActive = true,
            EmailVerified = false,
            EmailVerificationToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
            EmailVerificationTokenExpiry = DateTime.UtcNow.AddHours(24),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        user.PasswordHash = hasher.HashPassword(user, model.Password);

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        var verifyLink = Url.Action(
            "VerifyEmail",
            "User",
            new { token = user.EmailVerificationToken, email = user.Email },
            Request.Scheme);

        if (!string.IsNullOrEmpty(verifyLink))
        {
            _logger.LogInformation("Register: Sending verification email to {Email} with link {VerifyLink}", user.Email, verifyLink);
            await _emailService.SendEmailVerificationAsync(user.Email, verifyLink);
        }

        ViewData["SuccessMessage"] = "Registration successful! Please check your email to verify your account before logging in.";
        return View(new RegisterViewModel());
    }

    // GET: /verify-email
    [HttpGet("verify-email")]
    public async Task<IActionResult> VerifyEmail(string? token, string? email)
    {
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(email))
        {
            ViewData["ErrorMessage"] = "Invalid verification link.";
            return View();
        }

        var normalizedEmail = email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

        if (user is null ||
            user.EmailVerificationToken != token ||
            user.EmailVerificationTokenExpiry is null ||
            user.EmailVerificationTokenExpiry <= DateTime.UtcNow)
        {
            ViewData["ErrorMessage"] = "Invalid or expired verification link.";
            return View();
        }

        user.EmailVerified = true;
        user.EmailVerificationToken = null;
        user.EmailVerificationTokenExpiry = null;
        user.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        ViewData["SuccessMessage"] = "Your email has been verified successfully! You can now sign in.";
        return View();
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

        if (!user.EmailVerified)
        {
            ModelState.AddModelError(string.Empty, "Please verify your email address before logging in.");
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
        var authProperties = new AuthenticationProperties
        {
            IsPersistent = model.RememberMe
        };

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            authProperties);

        return RedirectToAction(nameof(Profile));
    }

    // GET: /inventory
    [Authorize(Roles = "User")]
    [HttpGet("inventory")]
    public async Task<IActionResult> Inventory(string? search, int? categoryId, int? brandId, string? stockStatus, int page = 1)
    {
        const int pageSize = 8;
        if (page < 1) page = 1;

        var query = _db.Products
            .Include(p => p.Category)
            .Include(p => p.Brand)
            .Include(p => p.Images)
            .Where(p => p.IsActive && (p.Category == null || p.Category.IsActive));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(p =>
                p.Name.ToLower().Contains(term) ||
                p.ProductCode.ToLower().Contains(term) ||
                (p.Description != null && p.Description.ToLower().Contains(term)));
        }

        if (categoryId.HasValue)
        {
            query = query.Where(p => p.CategoryId == categoryId.Value);
        }

        if (brandId.HasValue)
        {
            query = query.Where(p => p.BrandId == brandId.Value);
        }

        if (!string.IsNullOrWhiteSpace(stockStatus))
        {
            query = stockStatus.ToLowerInvariant() switch
            {
                "instock" => query.Where(p => p.StockQuantity > p.LowStockThreshold),
                "lowstock" => query.Where(p => p.StockQuantity > 0 && p.StockQuantity <= p.LowStockThreshold),
                "outofstock" => query.Where(p => p.StockQuantity <= 0),
                _ => query
            };
        }

        var totalCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        if (page > totalPages) page = totalPages;

        var products = await query
            .OrderByDescending(p => p.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var categories = await _db.Categories
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .ToListAsync();

        var brands = await _db.Brands
            .Where(b => b.IsActive)
            .OrderBy(b => b.Name)
            .ToListAsync();

        var model = new UserInventoryViewModel
        {
            Products = products,
            Categories = categories,
            Brands = brands,
            Search = search,
            CategoryId = categoryId,
            BrandId = brandId,
            StockStatus = stockStatus,
            CurrentPage = page,
            TotalPages = totalPages,
            TotalCount = totalCount
        };

        return View(model);
    }

    // GET: /inventory/product/{id}
    [Authorize(Roles = "User")]
    [HttpGet("inventory/product/{id:int}")]
    public async Task<IActionResult> ProductDetail(int id)
    {
        var product = await _db.Products
            .Include(p => p.Category)
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == id && p.IsActive);

        if (product is null)
        {
            return NotFound();
        }

        return View(product);
    }

    // GET: /cart
    [Authorize(Roles = "User")]
    [HttpGet("cart")]
    public async Task<IActionResult> Cart()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return RedirectToAction(nameof(Login));
        }

        var items = await _db.CartItems
            .Include(c => c.Product!)
                .ThenInclude(p => p.Images)
            .Include(c => c.Product!)
                .ThenInclude(p => p.Category)
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync();

        return View(items);
    }

    // POST: /cart/add
    [Authorize(Roles = "User")]
    [HttpPost("cart/add")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddToCart(int productId, int quantity = 1)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return RedirectToAction(nameof(Login));
        }

        var product = await _db.Products.FindAsync(productId);
        if (product is null || !product.IsActive)
        {
            return NotFound();
        }

        if (product.StockQuantity <= 0)
        {
            TempData["ErrorMessage"] = "This product is currently out of stock.";
            return RedirectToAction(nameof(ProductDetail), new { id = productId });
        }

        if (quantity < 1) quantity = 1;

        var existingItem = await _db.CartItems
            .FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId);

        if (existingItem is not null)
        {
            var newQty = existingItem.Quantity + quantity;
            if (newQty > product.StockQuantity)
            {
                TempData["ErrorMessage"] = $"Maximum available stock is {product.StockQuantity}. You already have {existingItem.Quantity} in your cart.";
                return RedirectToAction(nameof(ProductDetail), new { id = productId });
            }

            existingItem.Quantity = newQty;
            existingItem.UpdatedAt = DateTime.UtcNow;
        }
        else
        {
            if (quantity > product.StockQuantity)
            {
                TempData["ErrorMessage"] = $"Maximum available stock is {product.StockQuantity}.";
                return RedirectToAction(nameof(ProductDetail), new { id = productId });
            }

            _db.CartItems.Add(new CartItem
            {
                UserId = userId,
                ProductId = productId,
                Quantity = quantity,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync();
        TempData["SuccessMessage"] = $"'{product.Name}' added to cart.";
        return RedirectToAction(nameof(Cart));
    }

    // POST: /cart/update-quantity
    [Authorize(Roles = "User")]
    [HttpPost("cart/update-quantity")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateCartQuantity(int cartItemId, int quantity)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return RedirectToAction(nameof(Login));
        }

        var item = await _db.CartItems
            .Include(c => c.Product)
            .FirstOrDefaultAsync(c => c.Id == cartItemId && c.UserId == userId);

        if (item is null || item.Product is null)
        {
            return RedirectToAction(nameof(Cart));
        }

        if (quantity <= 0)
        {
            _db.CartItems.Remove(item);
            await _db.SaveChangesAsync();
            TempData["SuccessMessage"] = "Item removed from cart.";
            return RedirectToAction(nameof(Cart));
        }

        if (quantity > item.Product.StockQuantity)
        {
            TempData["ErrorMessage"] = $"Maximum stock reached! Only {item.Product.StockQuantity} unit(s) available for '{item.Product.Name}'.";
            return RedirectToAction(nameof(Cart));
        }

        item.Quantity = quantity;
        item.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        TempData["SuccessMessage"] = "Cart quantity updated.";
        return RedirectToAction(nameof(Cart));
    }

    // POST: /cart/remove/{id}
    [Authorize(Roles = "User")]
    [HttpPost("cart/remove/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveFromCart(int id)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return RedirectToAction(nameof(Login));
        }

        var item = await _db.CartItems.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);
        if (item is not null)
        {
            _db.CartItems.Remove(item);
            await _db.SaveChangesAsync();
            TempData["SuccessMessage"] = "Item removed from cart.";
        }

        return RedirectToAction(nameof(Cart));
    }

    // POST: /cart/send-quotation
    [Authorize(Roles = "User")]
    [HttpPost("cart/send-quotation")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendQuotation()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return RedirectToAction(nameof(Login));
        }

        var items = await _db.CartItems.Where(c => c.UserId == userId).ToListAsync();
        if (items.Count == 0)
        {
            TempData["ErrorMessage"] = "Your cart is empty.";
            return RedirectToAction(nameof(Cart));
        }

        _db.CartItems.RemoveRange(items);
        await _db.SaveChangesAsync();

        TempData["SuccessMessage"] = "Quotation request sent successfully! Our team will contact you soon.";
        return RedirectToAction(nameof(Cart));
    }

    // GET: /profile
    [Authorize(Roles = "User")]
    [HttpGet("profile")]
    public async Task<IActionResult> Profile()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return RedirectToAction(nameof(Login));
        }

        var user = await _db.Users.FindAsync(userId);
        if (user is null)
        {
            return RedirectToAction(nameof(Login));
        }

        var model = new ProfileViewModel
        {
            FullName = user.FullName,
            Email = user.Email,
            ContactNumber = user.ContactNumber ?? string.Empty,
            ExistingProfileImagePath = user.ProfileImagePath
        };

        return View(model);
    }

    // POST: /profile
    [Authorize(Roles = "User")]
    [HttpPost("profile")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return RedirectToAction(nameof(Login));
        }

        var user = await _db.Users.FindAsync(userId);
        if (user is null)
        {
            return RedirectToAction(nameof(Login));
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
        user.ContactNumber = model.ContactNumber.Trim();
        user.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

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
            ModelState.AddModelError(nameof(model.Email), "No account found with this email address.");
            return View(model);
        }

        user.ResetPasswordToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        user.ResetPasswordTokenExpiry = DateTime.UtcNow.AddMinutes(30);
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        var resetLink = Url.Action(
            "ResetPassword",
            "User",
            new { token = user.ResetPasswordToken, email = user.Email },
            Request.Scheme);

        if (!string.IsNullOrEmpty(resetLink))
        {
            _logger.LogInformation("ForgotPassword: Sending reset email to {Email} with link {ResetLink}", user.Email, resetLink);
            try
            {
                await _emailService.SendPasswordResetEmailAsync(user.Email, resetLink);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ForgotPassword: Failed to send reset email to {Email}", user.Email);
                ModelState.AddModelError(string.Empty, $"Failed to send email: {ex.Message}");
                return View(model);
            }
        }

        ViewData["SuccessMessage"] = "A password reset link has been sent to your email address.";
        return View(new ForgotPasswordViewModel());
    }

    // GET: /reset-password
    [HttpGet("reset-password")]
    public IActionResult ResetPassword(string? token, string? email)
    {
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(email))
        {
            return RedirectToAction(nameof(Login));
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

    // GET: /change-password
    [Authorize(Roles = "User")]
    [HttpGet("change-password")]
    public IActionResult ChangePassword()
    {
        return View(new ChangePasswordViewModel());
    }

    // POST: /change-password
    [Authorize(Roles = "User")]
    [HttpPost("change-password")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return RedirectToAction(nameof(Login));
        }

        var user = await _db.Users.FindAsync(userId);
        if (user is null)
        {
            return RedirectToAction(nameof(Login));
        }

        var hasher = new PasswordHasher<User>();
        var verifyResult = hasher.VerifyHashedPassword(user, user.PasswordHash, model.CurrentPassword);
        if (verifyResult == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError(nameof(model.CurrentPassword), "Current password is incorrect.");
            return View(model);
        }

        user.PasswordHash = hasher.HashPassword(user, model.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        ViewData["SuccessMessage"] = "Your password has been changed successfully.";
        return View(new ChangePasswordViewModel());
    }

    // POST: /logout
    [HttpPost("logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }
}
