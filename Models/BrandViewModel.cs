using System.ComponentModel.DataAnnotations;

namespace AdminAuthAsp.Models;

public class BrandViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Brand name is required.")]
    [MaxLength(100, ErrorMessage = "Brand name cannot exceed 100 characters.")]
    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}
