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
            new("ProfileImage", user.ProfileImagePath ?? string.Empty),
            new("TimeZoneId", user.TimeZoneId ?? "UTC")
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

        var items = await _db.CartItems
            .Include(c => c.Product)
            .Where(c => c.UserId == userId)
            .ToListAsync();

        if (items.Count == 0)
        {
            TempData["ErrorMessage"] = "Your cart is empty.";
            return RedirectToAction(nameof(Cart));
        }

        var quotation = new Quotation
        {
            QuotationCode = $"QT-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
            CreatedBy = userId,
            CreatedAt = DateTime.UtcNow,
            Products = items
                .Where(i => i.Product != null)
                .Select(i => new QuotationProduct
                {
                    ProductId = i.ProductId,
                    Quantity = i.Quantity,
                    Price = i.Product!.Price
                }).ToList(),
            Statuses = new List<QuotationStatus>
            {
                new()
                {
                    Status = "Quotation Requested",
                    CreatedBy = userId,
                    CreatedAt = DateTime.UtcNow
                }
            }
        };

        _db.Quotations.Add(quotation);
        _db.CartItems.RemoveRange(items);
        await _db.SaveChangesAsync();

        var user = await _db.Users.FindAsync(userId);
        _db.Notifications.Add(new Notification
        {
            RecipientRole = "Admin",
            UserId = null,
            QuotationId = quotation.Id,
            Message = $"New quotation {quotation.QuotationCode} from {user?.FullName ?? "a user"}.",
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        try
        {
            var adminEmail = await _db.Admins.Select(a => a.Email).FirstOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(adminEmail))
            {
                await _emailService.SendAdminQuotationNotificationAsync(
                    adminEmail,
                    quotation.QuotationCode,
                    user?.FullName ?? "A user",
                    quotation.Products.Count);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SendQuotation: Failed to send admin notification for {QuotationCode}", quotation.QuotationCode);
        }

        TempData["SuccessMessage"] = $"Quotation {quotation.QuotationCode} sent successfully!";
        return RedirectToAction(nameof(Quotations));
    }

    // GET: /quotations
    [Authorize(Roles = "User")]
    [HttpGet("quotations")]
    public async Task<IActionResult> Quotations(string? status)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return RedirectToAction(nameof(Login));
        }

        var quotations = await _db.Quotations
            .Include(q => q.Statuses)
            .Include(q => q.Products)
            .Where(q => q.CreatedBy == userId)
            .OrderByDescending(q => q.CreatedAt)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(status))
        {
            quotations = quotations
                .Where(q =>
                {
                    var latest = q.Statuses.OrderByDescending(s => s.CreatedAt).FirstOrDefault()?.Status ?? "Quotation Requested";
                    return latest.Equals(status, StringComparison.OrdinalIgnoreCase);
                })
                .ToList();
        }

        ViewData["SelectedStatus"] = status;
        return View(quotations);
    }

    // GET: /quotations/{id}
    [Authorize(Roles = "User")]
    [HttpGet("quotations/{id:int}")]
    public async Task<IActionResult> QuotationDetail(int id)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return RedirectToAction(nameof(Login));
        }

        var quotation = await _db.Quotations
            .Include(q => q.Statuses.OrderBy(s => s.CreatedAt))
            .Include(q => q.Products)
                .ThenInclude(qp => qp.Product!)
                    .ThenInclude(p => p.Images)
            .FirstOrDefaultAsync(q => q.Id == id && q.CreatedBy == userId);

        if (quotation is null)
        {
            return NotFound();
        }

        return View(quotation);
    }

    // POST: /quotations/update-status/{id}
    [Authorize(Roles = "User")]
    [HttpPost("quotations/update-status/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateQuotationStatus(int id, string status)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return RedirectToAction(nameof(Login));
        }

        var allowedUserStatuses = new[] { "Delivered", "Cancelled" };
        if (string.IsNullOrWhiteSpace(status) || !allowedUserStatuses.Contains(status.Trim()))
        {
            TempData["ErrorMessage"] = "Invalid status update.";
            return RedirectToAction(nameof(QuotationDetail), new { id });
        }

        var quotation = await _db.Quotations
            .FirstOrDefaultAsync(q => q.Id == id && q.CreatedBy == userId);

        if (quotation is null)
        {
            return NotFound();
        }

        var trimmedStatus = status.Trim();
        _db.QuotationStatuses.Add(new QuotationStatus
        {
            QuotationId = quotation.Id,
            Status = trimmedStatus,
            CreatedBy = userId,
            CreatedAt = DateTime.UtcNow
        });

        _db.Notifications.Add(new Notification
        {
            RecipientRole = "Admin",
            UserId = null,
            QuotationId = quotation.Id,
            Message = $"User marked quotation {quotation.QuotationCode} as '{trimmedStatus}'.",
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Quotation status updated to '{trimmedStatus}'.";
        return RedirectToAction(nameof(QuotationDetail), new { id });
    }

    // GET: /notifications/open/{id}
    [Authorize(Roles = "User")]
    [HttpGet("notifications/open/{id:int}")]
    public async Task<IActionResult> OpenNotification(int id)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out var userId))
        {
            return RedirectToAction(nameof(Login));
        }

        var notification = await _db.Notifications
            .FirstOrDefaultAsync(n => n.Id == id && n.RecipientRole == "User" && n.UserId == userId);

        if (notification is null)
        {
            return RedirectToAction(nameof(Quotations));
        }

        notification.IsRead = true;
        await _db.SaveChangesAsync();

        return RedirectToAction(nameof(QuotationDetail), new { id = notification.QuotationId });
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
            ExistingProfileImagePath = user.ProfileImagePath,
            TimeZoneId = user.TimeZoneId,
            TimeZones = TimeZoneHelper.GetTimeZoneList()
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
        model.TimeZones = TimeZoneHelper.GetTimeZoneList();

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
            new("ProfileImage", user.ProfileImagePath ?? string.Empty),
            new("TimeZoneId", user.TimeZoneId ?? "UTC")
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
