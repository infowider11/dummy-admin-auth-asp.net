using AdminAuthAsp.Data;
using AdminAuthAsp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace AdminAuthAsp.Controllers;

[Authorize]
public class ProductController : Controller
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;

    public ProductController(AppDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    // GET: /admin/products
    [HttpGet("admin/products")]
    public async Task<IActionResult> Index()
    {
        var products = await _db.Products
            .Include(p => p.Category)
            .Include(p => p.Images)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();

        return View(products);
    }

    // GET: /admin/products/create
    [HttpGet("admin/products/create")]
    public async Task<IActionResult> Create()
    {
        var model = new ProductViewModel
        {
            Categories = await LoadCategoriesAsync()
        };
        return View(model);
    }

    // POST: /admin/products/create
    [HttpPost("admin/products/create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.Categories = await LoadCategoriesAsync();
            return View(model);
        }

        var savedPaths = await SaveProductImagesAsync(model.Images);
        if (!ModelState.IsValid)
        {
            model.Categories = await LoadCategoriesAsync();
            return View(model);
        }

        var product = new Product
        {
            Name = model.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
            Price = model.Price,
            Mrp = model.Mrp,
            CategoryId = model.CategoryId!.Value,
            IsActive = model.IsActive,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Images = savedPaths.Select(path => new ProductImage
            {
                ImagePath = path,
                CreatedAt = DateTime.UtcNow
            }).ToList()
        };

        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Product '{product.Name}' created successfully.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /admin/products/edit/{id}
    [HttpGet("admin/products/edit/{id:int}")]
    public async Task<IActionResult> Edit(int id)
    {
        var product = await _db.Products
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product is null)
        {
            return RedirectToAction(nameof(Index));
        }

        var model = new ProductViewModel
        {
            Id = product.Id,
            Name = product.Name,
            Description = product.Description,
            Price = product.Price,
            Mrp = product.Mrp,
            CategoryId = product.CategoryId,
            Categories = await LoadCategoriesAsync(),
            IsActive = product.IsActive,
            ExistingImages = product.Images
        };

        return View(model);
    }

    // POST: /admin/products/edit/{id}
    [HttpPost("admin/products/edit/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ProductViewModel model)
    {
        var product = await _db.Products
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product is null)
        {
            return RedirectToAction(nameof(Index));
        }

        model.ExistingImages = product.Images;

        if (!ModelState.IsValid)
        {
            model.Categories = await LoadCategoriesAsync();
            return View(model);
        }

        var newPaths = await SaveProductImagesAsync(model.Images);
        if (!ModelState.IsValid)
        {
            model.Categories = await LoadCategoriesAsync();
            return View(model);
        }

        foreach (var path in newPaths)
        {
            product.Images.Add(new ProductImage
            {
                ImagePath = path,
                CreatedAt = DateTime.UtcNow
            });
        }

        product.Name = model.Name.Trim();
        product.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();
        product.Price = model.Price;
        product.Mrp = model.Mrp;
        product.CategoryId = model.CategoryId!.Value;
        product.IsActive = model.IsActive;
        product.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Product '{product.Name}' updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    // POST: /admin/products/delete-image/{imageId}
    [HttpPost("admin/products/delete-image/{imageId:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteImage(int imageId)
    {
        var image = await _db.ProductImages.FindAsync(imageId);
        if (image is null)
        {
            return RedirectToAction(nameof(Index));
        }

        var productId = image.ProductId;
        _db.ProductImages.Remove(image);
        await _db.SaveChangesAsync();

        TempData["SuccessMessage"] = "Product image removed.";
        return RedirectToAction(nameof(Edit), new { id = productId });
    }

    // POST: /admin/products/toggle-status/{id}
    [HttpPost("admin/products/toggle-status/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        var product = await _db.Products.FindAsync(id);
        if (product is not null)
        {
            product.IsActive = !product.IsActive;
            product.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            var statusText = product.IsActive ? "activated" : "deactivated";
            TempData["SuccessMessage"] = $"Product '{product.Name}' has been {statusText}.";
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<List<SelectListItem>> LoadCategoriesAsync()
    {
        return await _db.Categories
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = c.Name
            })
            .ToListAsync();
    }

    private async Task<List<string>> SaveProductImagesAsync(List<IFormFile>? images)
    {
        var savedPaths = new List<string>();
        if (images is null || images.Count == 0)
        {
            return savedPaths;
        }

        var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };
        var uploadsFolder = Path.Combine(_env.WebRootPath, "uploads", "products");
        Directory.CreateDirectory(uploadsFolder);

        foreach (var image in images)
        {
            if (image.Length == 0)
            {
                continue;
            }

            var extension = Path.GetExtension(image.FileName).ToLowerInvariant();
            if (!allowedExtensions.Contains(extension))
            {
                ModelState.AddModelError(nameof(ProductViewModel.Images), "Only .jpg, .jpeg, .png, and .webp images are allowed.");
                return savedPaths;
            }

            var fileName = $"prod_{Guid.NewGuid():N}{extension}";
            var filePath = Path.Combine(uploadsFolder, fileName);

            await using var stream = new FileStream(filePath, FileMode.Create);
            await image.CopyToAsync(stream);

            savedPaths.Add($"/uploads/products/{fileName}");
        }

        return savedPaths;
    }
}
