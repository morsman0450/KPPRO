namespace Drevenka.Core.Entities;

/// <summary>
/// Zboží v nabídce e-shopu (např. dřevěná káča, kostky).
/// Každá barevná či materiálová varianta má svůj vlastní kód (SKU) a vlastní skladové zásoby.
/// </summary>
public class Product
{
    public int Id { get; set; }

    /// <summary>
    /// Unikátní kód produktu (SKU), např. "KACA-CERV-01".
    /// </summary>
    public string Sku { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Nákupní cena od dodavatele.
    /// </summary>
    public decimal PurchasePrice { get; set; }

    /// <summary>
    /// Aktuální prodejní cena v e-shopu.
    /// </summary>
    public decimal SellingPrice { get; set; }

    /// <summary>
    /// Minimální doporučená zásoba pro včasné doobjednání.
    /// </summary>
    public int MinStockLevel { get; set; } = 5;

    // Vazba M:N na kategorie
    public ICollection<ProductCategory> ProductCategories { get; set; } = new List<ProductCategory>();

    // Skladové zásoby po skladech
    public ICollection<StockItem> StockItems { get; set; } = new List<StockItem>();

    // Položky v objednávkách
    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();

    // Auditní pohyby
    public ICollection<StockMovement> StockMovements { get; set; } = new List<StockMovement>();
}
