using AdminAuthAsp.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AdminAuthAsp.Controllers;

[Authorize(Roles = "Admin")]
public class InventoryController : Controller
{
    private readonly AppDbContext _db;

    public InventoryController(AppDbContext db)
    {
        _db = db;
    }

    // GET: /admin/inventory
    [HttpGet("admin/inventory")]
    public async Task<IActionResult> Index()
    {
        var products = await _db.Products
            .Include(p => p.Category)
            .OrderBy(p => p.StockQuantity)
            .ThenBy(p => p.Name)
            .ToListAsync();

        return View(products);
    }

    // POST: /admin/inventory/update/{id}
    [HttpPost("admin/inventory/update/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStock(int id, int stockQuantity, int lowStockThreshold)
    {
        var product = await _db.Products.FindAsync(id);
        if (product is null)
        {
            return RedirectToAction(nameof(Index));
        }

        if (stockQuantity < 0 || lowStockThreshold < 0)
        {
            TempData["ErrorMessage"] = "Stock quantity and low stock threshold cannot be negative.";
            return RedirectToAction(nameof(Index));
        }

        product.StockQuantity = stockQuantity;
        product.LowStockThreshold = lowStockThreshold;
        product.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Inventory updated for '{product.Name}' (Stock: {product.StockQuantity}).";
        return RedirectToAction(nameof(Index));
    }
}
