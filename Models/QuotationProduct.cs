using System.ComponentModel.DataAnnotations.Schema;

namespace AdminAuthAsp.Models;

public class QuotationProduct
{
    public int Id { get; set; }

    public int QuotationId { get; set; }

    public Quotation? Quotation { get; set; }

    public int ProductId { get; set; }

    public Product? Product { get; set; }

    public int Quantity { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Price { get; set; }
}
