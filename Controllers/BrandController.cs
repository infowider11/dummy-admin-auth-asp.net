using AdminAuthAsp.Data;
using AdminAuthAsp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AdminAuthAsp.Controllers;

[Authorize(Roles = "Admin")]
public class BrandController : Controller
{
    private readonly AppDbContext _db;

    public BrandController(AppDbContext db)
    {
        _db = db;
    }

    // GET: /admin/brands
    [HttpGet("admin/brands")]
    public async Task<IActionResult> Index()
    {
        var brands = await _db.Brands
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync();

        return View(brands);
    }

    // GET: /admin/brands/create
    [HttpGet("admin/brands/create")]
    public IActionResult Create()
    {
        return View(new BrandViewModel());
    }

    // POST: /admin/brands/create
    [HttpPost("admin/brands/create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BrandViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var normalizedName = model.Name.Trim().ToLower();
        if (await _db.Brands.AnyAsync(b => b.Name.ToLower() == normalizedName))
        {
            ModelState.AddModelError(nameof(model.Name), "This brand name already exists.");
            return View(model);
        }

        var brand = new Brand
        {
            Name = model.Name.Trim(),
            IsActive = model.IsActive,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _db.Brands.Add(brand);
        await _db.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Brand '{brand.Name}' created successfully.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /admin/brands/edit/{id}
    [HttpGet("admin/brands/edit/{id:int}")]
    public async Task<IActionResult> Edit(int id)
    {
        var brand = await _db.Brands.FindAsync(id);
        if (brand is null)
        {
            return RedirectToAction(nameof(Index));
        }

        var model = new BrandViewModel
        {
            Id = brand.Id,
            Name = brand.Name,
            IsActive = brand.IsActive
        };

        return View(model);
    }

    // POST: /admin/brands/edit/{id}
    [HttpPost("admin/brands/edit/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, BrandViewModel model)
    {
        var brand = await _db.Brands.FindAsync(id);
        if (brand is null)
        {
            return RedirectToAction(nameof(Index));
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var normalizedName = model.Name.Trim().ToLower();
        if (await _db.Brands.AnyAsync(b => b.Name.ToLower() == normalizedName))
        {
            ModelState.AddModelError(nameof(model.Name), "This brand name already exists.");
            return View(model);
        }

        brand.Name = model.Name.Trim();
        brand.IsActive = model.IsActive;
        brand.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Brand '{brand.Name}' updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    // POST: /admin/brands/toggle-status/{id}
    [HttpPost("admin/brands/toggle-status/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        var brand = await _db.Brands.FindAsync(id);
        if (brand is not null)
        {
            brand.IsActive = !brand.IsActive;
            brand.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            var statusText = brand.IsActive ? "activated" : "deactivated";
            TempData["SuccessMessage"] = $"Brand '{brand.Name}' has been {statusText}.";
        }

        return RedirectToAction(nameof(Index));
    }

    // POST: /admin/brands/delete/{id}
    [HttpPost("admin/brands/delete/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var brand = await _db.Brands.FindAsync(id);
        if (brand is not null)
        {
            var productsWithBrand = await _db.Products.Where(p => p.BrandId == id).ToListAsync();
            foreach (var product in productsWithBrand)
            {
                product.BrandId = null;
            }

            _db.Brands.Remove(brand);
            await _db.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Brand '{brand.Name}' deleted successfully.";
        }

        return RedirectToAction(nameof(Index));
    }
}
