using System.Security.Claims;
using AdminAuthAsp.Data;
using AdminAuthAsp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AdminAuthAsp.Controllers;

[Authorize(Roles = "Admin")]
public class QuotationController : Controller
{
    private readonly AppDbContext _db;

    public QuotationController(AppDbContext db)
    {
        _db = db;
    }

    // GET: /admin/quotations
    [HttpGet("admin/quotations")]
    public async Task<IActionResult> Index()
    {
        var quotations = await _db.Quotations
            .Include(q => q.Statuses)
            .Include(q => q.Products)
            .OrderByDescending(q => q.CreatedAt)
            .ToListAsync();

        var userIds = quotations.Select(q => q.CreatedBy).Distinct().ToList();
        var users = await _db.Users
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName);

        ViewData["UserNames"] = users;
        return View(quotations);
    }

    // GET: /admin/quotations/{id}
    [HttpGet("admin/quotations/{id:int}")]
    public async Task<IActionResult> Detail(int id)
    {
        var quotation = await _db.Quotations
            .Include(q => q.Statuses.OrderBy(s => s.CreatedAt))
            .Include(q => q.Products)
                .ThenInclude(qp => qp.Product!)
                    .ThenInclude(p => p.Images)
            .FirstOrDefaultAsync(q => q.Id == id);

        if (quotation is null)
        {
            return NotFound();
        }

        var user = await _db.Users.FindAsync(quotation.CreatedBy);
        ViewData["UserName"] = user?.FullName ?? "User";
        ViewData["UserEmail"] = user?.Email ?? "";

        return View(quotation);
    }

    // POST: /admin/quotations/update-status/{id}
    [HttpPost("admin/quotations/update-status/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, string status)
    {
        var allowedStatuses = new[] { "Quotation Requested", "Under Review", "Quoted", "Approved", "Dispatched", "Delivered", "Cancelled" };
        if (string.IsNullOrWhiteSpace(status) || !allowedStatuses.Contains(status.Trim()))
        {
            TempData["ErrorMessage"] = "Invalid quotation status.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        var quotation = await _db.Quotations
            .Include(q => q.Statuses)
            .Include(q => q.Products)
                .ThenInclude(qp => qp.Product)
            .FirstOrDefaultAsync(q => q.Id == id);

        if (quotation is null)
        {
            return NotFound();
        }

        var adminIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        int.TryParse(adminIdClaim, out var adminId);

        var alreadyApproved = quotation.Statuses.Any(s =>
            s.Status.Equals("Approved", StringComparison.OrdinalIgnoreCase));

        // Append new status entry (never overwrite history)
        _db.QuotationStatuses.Add(new QuotationStatus
        {
            QuotationId = quotation.Id,
            Status = status.Trim(),
            CreatedBy = adminId,
            CreatedAt = DateTime.UtcNow
        });

        // Deduct stock when approved for the first time
        if (status.Trim().Equals("Approved", StringComparison.OrdinalIgnoreCase) && !alreadyApproved)
        {
            foreach (var item in quotation.Products)
            {
                if (item.Product is not null)
                {
                    item.Product.StockQuantity = Math.Max(0, item.Product.StockQuantity - item.Quantity);
                    item.Product.UpdatedAt = DateTime.UtcNow;
                }
            }
        }

        // Notify user
        _db.Notifications.Add(new Notification
        {
            RecipientRole = "User",
            UserId = quotation.CreatedBy,
            QuotationId = quotation.Id,
            Message = $"Quotation {quotation.QuotationCode} status updated to '{status.Trim()}'.",
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Quotation status updated to '{status.Trim()}'.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    // GET: /admin/notifications/open/{id}
    [HttpGet("admin/notifications/open/{id:int}")]
    public async Task<IActionResult> OpenNotification(int id)
    {
        var notification = await _db.Notifications
            .FirstOrDefaultAsync(n => n.Id == id && n.RecipientRole == "Admin");

        if (notification is null)
        {
            return RedirectToAction(nameof(Index));
        }

        notification.IsRead = true;
        await _db.SaveChangesAsync();

        return RedirectToAction(nameof(Detail), new { id = notification.QuotationId });
    }
}
