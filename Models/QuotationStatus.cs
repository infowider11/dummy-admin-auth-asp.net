using System.ComponentModel.DataAnnotations;

namespace AdminAuthAsp.Models;

public class QuotationStatus
{
    public int Id { get; set; }

    public int QuotationId { get; set; }

    public Quotation? Quotation { get; set; }

    [Required]
    [MaxLength(50)]
    public string Status { get; set; } = string.Empty;

    public int CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
