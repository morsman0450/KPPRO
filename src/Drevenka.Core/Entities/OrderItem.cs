namespace Drevenka.Core.Entities;

/// <summary>
/// Položka zákaznické objednávky (vazba M:N mezi Order a Product).
/// Fixuje prodejní cenu v okamžiku prodeje, aby změna ceníku neovlivnila existující objednávky.
/// </summary>
public class OrderItem
{
    public int Id { get; set; }

    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    /// <summary>
    /// Sklad, ze kterého je tato konkrétní položka rezervována a následně expedována.
    /// </summary>
    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;

    public int Quantity { get; set; }

    /// <summary>
    /// Historicky zafixovaná prodejní cena za 1 kus v okamžiku vytvoření objednávky.
    /// </summary>
    public decimal UnitPrice { get; set; }
}
