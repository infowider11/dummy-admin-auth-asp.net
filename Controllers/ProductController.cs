using AdminAuthAsp.Data;
using AdminAuthAsp.Models;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QRCoder;

namespace AdminAuthAsp.Controllers;

[Authorize(Roles = "Admin")]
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
            .Include(p => p.Brand)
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
            Categories = await LoadCategoriesAsync(),
            Brands = await LoadBrandsAsync()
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
            model.Brands = await LoadBrandsAsync();
            return View(model);
        }

        var savedPaths = await SaveProductImagesAsync(model.Images);
        if (!ModelState.IsValid)
        {
            model.Categories = await LoadCategoriesAsync();
            model.Brands = await LoadBrandsAsync();
            return View(model);
        }

        var product = new Product
        {
            ProductCode = GenerateProductCode(),
            Name = model.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
            Price = model.Price,
            Mrp = model.Mrp,
            CategoryId = model.CategoryId!.Value,
            BrandId = model.BrandId,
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

        product.QrCodePath = await GenerateQrCodeAsync(product);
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
            BrandId = product.BrandId,
            Brands = await LoadBrandsAsync(),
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
            model.Brands = await LoadBrandsAsync();
            return View(model);
        }

        var newPaths = await SaveProductImagesAsync(model.Images);
        if (!ModelState.IsValid)
        {
            model.Categories = await LoadCategoriesAsync();
            model.Brands = await LoadBrandsAsync();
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
        product.BrandId = model.BrandId;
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

    // POST: /admin/products/delete/{id}
    [HttpPost("admin/products/delete/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var product = await _db.Products
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product is not null)
        {
            _db.ProductImages.RemoveRange(product.Images);
            _db.Products.Remove(product);
            await _db.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Product '{product.Name}' deleted successfully.";
        }

        return RedirectToAction(nameof(Index));
    }

    // GET: /admin/scanner
    [HttpGet("admin/scanner")]
    public IActionResult Scanner()
    {
        return View();
    }

    // GET: /admin/products/lookup?code=PRD-XXXXXXXX
    [HttpGet("admin/products/lookup")]
    public async Task<IActionResult> LookupByCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return Json(new { success = false, message = "Please enter or scan a valid QR code." });
        }

        var normalizedCode = code.Trim().ToUpperInvariant();
        Product? product = null;

        if (Uri.TryCreate(code.Trim(), UriKind.Absolute, out var uri))
        {
            var lastSegment = uri.Segments.LastOrDefault()?.TrimEnd('/');
            if (int.TryParse(lastSegment, out var productId))
            {
                product = await _db.Products
                    .Include(p => p.Category)
                    .Include(p => p.Images)
                    .FirstOrDefaultAsync(p => p.Id == productId);
            }
        }

        product ??= await _db.Products
            .Include(p => p.Category)
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.ProductCode.ToUpper() == normalizedCode);

        if (product is null)
        {
            return Json(new { success = false, message = $"No product found for code '{code.Trim()}'." });
        }

        return Json(new
        {
            success = true,
            product = new
            {
                id = product.Id,
                productCode = product.ProductCode,
                name = product.Name,
                description = product.Description,
                categoryName = product.Category?.Name ?? "Uncategorized",
                price = product.Price.ToString("0.00"),
                mrp = product.Mrp.ToString("0.00"),
                stockQuantity = product.StockQuantity,
                lowStockThreshold = product.LowStockThreshold,
                isActive = product.IsActive,
                qrCodePath = product.QrCodePath,
                images = product.Images.Select(i => i.ImagePath).ToList()
            }
        });
    }

    // GET: /admin/products/sample-excel
    [HttpGet("admin/products/sample-excel")]
    public IActionResult DownloadSampleExcel()
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Products");

        worksheet.Cell(1, 1).Value = "ProductName";
        worksheet.Cell(1, 2).Value = "CategoryName";
        worksheet.Cell(1, 3).Value = "BrandName";
        worksheet.Cell(1, 4).Value = "Price";
        worksheet.Cell(1, 5).Value = "Mrp";
        worksheet.Cell(1, 6).Value = "Images";

        worksheet.Cell(2, 1).Value = "Wireless Mouse";
        worksheet.Cell(2, 2).Value = "Electronics";
        worksheet.Cell(2, 3).Value = "Logitech";
        worksheet.Cell(2, 4).Value = 25.99;
        worksheet.Cell(2, 5).Value = 35.00;
        worksheet.Cell(2, 6).Value = "https://via.placeholder.com/400?text=Mouse1,https://via.placeholder.com/400?text=Mouse2";

        worksheet.Cell(3, 1).Value = "Cotton T-Shirt";
        worksheet.Cell(3, 2).Value = "Clothing";
        worksheet.Cell(3, 3).Value = "Nike";
        worksheet.Cell(3, 4).Value = 15.00;
        worksheet.Cell(3, 5).Value = 20.00;
        worksheet.Cell(3, 6).Value = "https://via.placeholder.com/400?text=Shirt1";

        worksheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(
            stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "sample-products.xlsx");
    }

    // POST: /admin/products/bulk-upload
    [HttpPost("admin/products/bulk-upload")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkUpload(IFormFile? excelFile)
    {
        if (excelFile is null || excelFile.Length == 0)
        {
            return Json(new { success = false, message = "Please select an Excel (.xlsx) file to upload." });
        }

        var extension = Path.GetExtension(excelFile.FileName).ToLowerInvariant();
        if (extension != ".xlsx")
        {
            return Json(new { success = false, message = "Only .xlsx Excel files are supported." });
        }

        try
        {
            var existingCategories = await _db.Categories
                .ToDictionaryAsync(c => c.Name.Trim().ToLowerInvariant(), c => c);
            var existingBrands = await _db.Brands
                .ToDictionaryAsync(b => b.Name.Trim().ToLowerInvariant(), b => b);

            var importedCount = 0;

            using var stream = excelFile.OpenReadStream();
            using var workbook = new XLWorkbook(stream);
            var worksheet = workbook.Worksheets.FirstOrDefault();

            if (worksheet is not null)
            {
                var lastRow = worksheet.LastRowUsed()?.RowNumber() ?? 1;

                for (var row = 2; row <= lastRow; row++)
                {
                    var productName = worksheet.Cell(row, 1).GetString().Trim();
                    var categoryName = worksheet.Cell(row, 2).GetString().Trim();
                    var brandName = worksheet.Cell(row, 3).GetString().Trim();
                    var priceParsed = decimal.TryParse(worksheet.Cell(row, 4).GetValue<string>(), out var price);
                    var mrpParsed = decimal.TryParse(worksheet.Cell(row, 5).GetValue<string>(), out var mrp);
                    var imagesRaw = worksheet.Cell(row, 6).GetString();

                    if (string.IsNullOrWhiteSpace(productName) ||
                        string.IsNullOrWhiteSpace(categoryName) ||
                        !priceParsed || !mrpParsed)
                    {
                        continue;
                    }

                    var categoryKey = categoryName.ToLowerInvariant();
                    if (!existingCategories.TryGetValue(categoryKey, out var category))
                    {
                        category = new Category
                        {
                            Name = categoryName,
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow,
                            UpdatedAt = DateTime.UtcNow
                        };
                        _db.Categories.Add(category);
                        await _db.SaveChangesAsync();
                        existingCategories[categoryKey] = category;
                    }

                    int? brandId = null;
                    if (!string.IsNullOrWhiteSpace(brandName))
                    {
                        var brandKey = brandName.ToLowerInvariant();
                        if (!existingBrands.TryGetValue(brandKey, out var brand))
                        {
                            brand = new Brand
                            {
                                Name = brandName,
                                IsActive = true,
                                CreatedAt = DateTime.UtcNow,
                                UpdatedAt = DateTime.UtcNow
                            };
                            _db.Brands.Add(brand);
                            await _db.SaveChangesAsync();
                            existingBrands[brandKey] = brand;
                        }
                        brandId = brand.Id;
                    }

                    var imageUrls = imagesRaw
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Where(url => !string.IsNullOrWhiteSpace(url))
                        .Select(url => new ProductImage
                        {
                            ImagePath = url,
                            CreatedAt = DateTime.UtcNow
                        })
                        .ToList();

                    var product = new Product
                    {
                        ProductCode = GenerateProductCode(),
                        Name = productName,
                        CategoryId = category.Id,
                        BrandId = brandId,
                        Price = price,
                        Mrp = mrp,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                        Images = imageUrls
                    };

                    _db.Products.Add(product);
                    importedCount++;
                }

                await _db.SaveChangesAsync();

                var importedProducts = _db.Products.Local.ToList();
                foreach (var prod in importedProducts)
                {
                    if (string.IsNullOrEmpty(prod.QrCodePath))
                    {
                        prod.QrCodePath = await GenerateQrCodeAsync(prod);
                    }
                }
                await _db.SaveChangesAsync();
            }

            return Json(new { success = true, message = $"{importedCount} product(s) imported successfully." });
        }
        catch (Exception ex)
        {
            var innerMessage = ex.InnerException?.Message ?? ex.Message;
            return Json(new { success = false, message = $"Upload failed: {innerMessage}" });
        }
    }

    private async Task<string> GenerateQrCodeAsync(Product product)
    {
        var qrContent = product.ProductCode;

        using var qrGenerator = new QRCodeGenerator();
        using var qrCodeData = qrGenerator.CreateQrCode(qrContent, QRCodeGenerator.ECCLevel.Q);
        var qrCode = new PngByteQRCode(qrCodeData);
        var qrBytes = qrCode.GetGraphic(10);

        var qrFolder = Path.Combine(_env.WebRootPath, "uploads", "qrcodes");
        Directory.CreateDirectory(qrFolder);

        var fileName = $"{product.ProductCode}.png";
        var filePath = Path.Combine(qrFolder, fileName);
        await System.IO.File.WriteAllBytesAsync(filePath, qrBytes);

        return $"/uploads/qrcodes/{fileName}";
    }

    private static string GenerateProductCode()
    {
        return $"PRD-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
    }

    private async Task<List<SelectListItem>> LoadBrandsAsync()
    {
        return await _db.Brands
            .Where(b => b.IsActive)
            .OrderBy(b => b.Name)
            .Select(b => new SelectListItem
            {
                Value = b.Id.ToString(),
                Text = b.Name
            })
            .ToListAsync();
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
