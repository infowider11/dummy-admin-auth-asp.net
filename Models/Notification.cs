using System.ComponentModel.DataAnnotations;

namespace AdminAuthAsp.Models;

public class Notification
{
    public int Id { get; set; }

    [Required]
    [MaxLength(20)]
    public string RecipientRole { get; set; } = string.Empty; // "Admin" or "User"

    public int? UserId { get; set; }

    public int QuotationId { get; set; }

    [Required]
    [MaxLength(255)]
    public string Message { get; set; } = string.Empty;

    public bool IsRead { get; set; } = false;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
