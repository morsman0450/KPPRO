namespace Drevenka.Core.Entities;

/// <summary>
/// Stav zásob daného produktu na konkrétním fyzickém skladu.
/// Striktně odděluje fyzický stav od rezervací.
/// </summary>
public class StockItem
{
    public int Id { get; set; }

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;

    /// <summary>
    /// Fyzické množství kusů ležících v regálech daného skladu.
    /// Nikdy nesmí klesnout pod nulu (vynuceno databází i aplikací).
    /// </summary>
    public int PhysicalQuantity { get; set; }

    /// <summary>
    /// Množství zarezervované pro přijaté, dosud neodeslané objednávky.
    /// </summary>
    public int ReservedQuantity { get; set; }

    /// <summary>
    /// Množství volně dostupné pro další prodej: Fyzické - Rezervované.
    /// </summary>
    public int AvailableQuantity => PhysicalQuantity - ReservedQuantity;
}
