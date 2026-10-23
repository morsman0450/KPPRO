namespace Drevenka.Core.Entities;

/// <summary>
/// Kategorie produktů (např. Pro batolata, Dárky do 500 Kč, Hlavolamy).
/// Produkt může patřit do více kategorií současně (vazba M:N).
/// </summary>
public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    // M:N vazba na produkty
    public ICollection<ProductCategory> ProductCategories { get; set; } = new List<ProductCategory>();
}
