using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace AdminAuthAsp.Models;

public class ProfileViewModel
{
    [Required(ErrorMessage = "Full name is required.")]
    [MaxLength(100, ErrorMessage = "Full name cannot exceed 100 characters.")]
    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mobile number is required.")]
    [Phone(ErrorMessage = "Please enter a valid mobile number.")]
    [MaxLength(20, ErrorMessage = "Mobile number cannot exceed 20 characters.")]
    public string ContactNumber { get; set; } = string.Empty;

    public string? ExistingProfileImagePath { get; set; }

    public IFormFile? ProfileImage { get; set; }

    [Required]
    public string TimeZoneId { get; set; } = "UTC";

    public List<SelectListItem> TimeZones { get; set; } = new();
}
