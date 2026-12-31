using System.ComponentModel.DataAnnotations;

namespace AdminAuthAsp.Models;

public class Quotation
{
    public int Id { get; set; }

    [Required]
    [MaxLength(50)]
    public string QuotationCode { get; set; } = string.Empty;

    public int CreatedBy { get; set; }

    public User? User { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<QuotationStatus> Statuses { get; set; } = new();

    public List<QuotationProduct> Products { get; set; } = new();
}
