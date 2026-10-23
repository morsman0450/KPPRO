namespace Drevenka.Core.Entities;

/// <summary>
/// Vazební entita M:N mezi produkty a kategoriemi.
/// </summary>
public class ProductCategory
{
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
}
