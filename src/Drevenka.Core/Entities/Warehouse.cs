namespace Drevenka.Core.Entities;

/// <summary>
/// Fyzický sklad (Centrální sklad Hradec Králové, Sklad Třebechovice pod Orebem).
/// </summary>
public class Warehouse
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    // Zásoby na tomto skladu
    public ICollection<StockItem> StockItems { get; set; } = new List<StockItem>();
}
