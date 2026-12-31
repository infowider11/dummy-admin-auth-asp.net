using AdminAuthAsp.Data;
using AdminAuthAsp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AdminAuthAsp.Controllers;

[Authorize(Roles = "Admin")]
public class CategoryController : Controller
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;

    public CategoryController(AppDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    // GET: /admin/categories
    [HttpGet("admin/categories")]
    public async Task<IActionResult> Index()
    {
        var categories = await _db.Categories
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync();

        return View(categories);
    }

    // GET: /admin/categories/create
    [HttpGet("admin/categories/create")]
    public IActionResult Create()
    {
        return View(new CategoryViewModel());
    }

    // POST: /admin/categories/create
    [HttpPost("admin/categories/create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CategoryViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var normalizedName = model.Name.Trim().ToLower();
        if (await _db.Categories.AnyAsync(c => c.Name.ToLower() == normalizedName))
        {
            ModelState.AddModelError(nameof(model.Name), "This category name already exists.");
            return View(model);
        }

        var imagePath = await SaveCategoryImageAsync(model.Image);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var category = new Category
        {
            Name = model.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
            ImagePath = imagePath,
            IsActive = model.IsActive,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Category '{category.Name}' created successfully.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /admin/categories/edit/{id}
    [HttpGet("admin/categories/edit/{id:int}")]
    public async Task<IActionResult> Edit(int id)
    {
        var category = await _db.Categories.FindAsync(id);
        if (category is null)
        {
            return RedirectToAction(nameof(Index));
        }

        var model = new CategoryViewModel
        {
            Id = category.Id,
            Name = category.Name,
            Description = category.Description,
            IsActive = category.IsActive,
            ExistingImagePath = category.ImagePath
        };

        return View(model);
    }

    // POST: /admin/categories/edit/{id}
    [HttpPost("admin/categories/edit/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, CategoryViewModel model)
    {
        var category = await _db.Categories.FindAsync(id);
        if (category is null)
        {
            return RedirectToAction(nameof(Index));
        }

        model.ExistingImagePath = category.ImagePath;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var normalizedEditName = model.Name.Trim().ToLower();
        if (await _db.Categories.AnyAsync(c => c.Id != id && c.Name.ToLower() == normalizedEditName))
        {
            ModelState.AddModelError(nameof(model.Name), "This category name already exists.");
            return View(model);
        }

        var normalizedName = model.Name.Trim().ToLower();
        if (await _db.Categories.AnyAsync(c => c.Name.ToLower() == normalizedName))
        {
            ModelState.AddModelError(nameof(model.Name), "This category name already exists.");
            return View(model);
        }

        if (model.Image is not null && model.Image.Length > 0)
        {
            var newImagePath = await SaveCategoryImageAsync(model.Image);
            if (!ModelState.IsValid)
            {
                return View(model);
            }
            category.ImagePath = newImagePath;
        }

        category.Name = model.Name.Trim();
        category.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();
        category.IsActive = model.IsActive;
        category.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Category '{category.Name}' updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    // POST: /admin/categories/toggle-status/{id}
    [HttpPost("admin/categories/toggle-status/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        var category = await _db.Categories.FindAsync(id);
        if (category is not null)
        {
            category.IsActive = !category.IsActive;
            category.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            var statusText = category.IsActive ? "activated" : "deactivated";
            TempData["SuccessMessage"] = $"Category '{category.Name}' has been {statusText}.";
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<string?> SaveCategoryImageAsync(IFormFile? image)
    {
        if (image is null || image.Length == 0)
        {
            return null;
        }

        var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };
        var extension = Path.GetExtension(image.FileName).ToLowerInvariant();
        if (!allowedExtensions.Contains(extension))
        {
            ModelState.AddModelError(nameof(CategoryViewModel.Image), "Only .jpg, .jpeg, .png, and .webp images are allowed.");
            return null;
        }

        var uploadsFolder = Path.Combine(_env.WebRootPath, "uploads", "categories");
        Directory.CreateDirectory(uploadsFolder);

        var fileName = $"cat_{Guid.NewGuid():N}{extension}";
        var filePath = Path.Combine(uploadsFolder, fileName);

        await using var stream = new FileStream(filePath, FileMode.Create);
        await image.CopyToAsync(stream);

        return $"/uploads/categories/{fileName}";
    }
}
