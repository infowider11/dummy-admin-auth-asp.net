using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace AdminAuthAsp.Models;

public class ProductViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Product name is required.")]
    [MaxLength(500, ErrorMessage = "Product name cannot exceed 500 characters.")]
    public string Name { get; set; } = string.Empty;

    [MaxLength(2000, ErrorMessage = "Description cannot exceed 2000 characters.")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Price is required.")]
    [Range(0.01, 9999999, ErrorMessage = "Price must be greater than 0.")]
    public decimal Price { get; set; }

    [Required(ErrorMessage = "MRP is required.")]
    [Range(0.01, 9999999, ErrorMessage = "MRP must be greater than 0.")]
    public decimal Mrp { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Stock quantity cannot be negative.")]
    public int StockQuantity { get; set; } = 0;

    [Range(0, int.MaxValue, ErrorMessage = "Low stock threshold cannot be negative.")]
    public int LowStockThreshold { get; set; } = 5;

    [Required(ErrorMessage = "Please select a category.")]
    public int? CategoryId { get; set; }

    public List<SelectListItem> Categories { get; set; } = new();

    public int? BrandId { get; set; }

    public List<SelectListItem> Brands { get; set; } = new();

    public bool IsActive { get; set; } = true;

    public List<ProductImage> ExistingImages { get; set; } = new();

    public List<IFormFile>? Images { get; set; }
}
