namespace AdminAuthAsp.Models;

public class StorefrontViewModel
{
    public List<Category> Categories { get; set; } = new();
    public List<Product> Products { get; set; } = new();
    public int? SelectedCategoryId { get; set; }
}
