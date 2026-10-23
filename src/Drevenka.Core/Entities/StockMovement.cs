using Drevenka.Core.Enums;

namespace Drevenka.Core.Entities;

/// <summary>
/// Neměnný auditní záznam o jakémkoliv pohybu zásob (deník pohybů / ledger).
/// Zajišťuje 100% zpětnou dohledatelnost každého kusu zboží.
/// </summary>
public class StockMovement
{
    public int Id { get; set; }

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    /// <summary>
    /// Sklad, ze kterého se zboží vydalo nebo přesunulo (null při přímém naskladnění).
    /// </summary>
    public int? SourceWarehouseId { get; set; }
    public Warehouse? SourceWarehouse { get; set; }

    /// <summary>
    /// Sklad, kam bylo zboží přijato nebo přesunuto (null při výdeji zákazníkovi).
    /// </summary>
    public int? TargetWarehouseId { get; set; }
    public Warehouse? TargetWarehouse { get; set; }

    public MovementType MovementType { get; set; }

    public int Quantity { get; set; }

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Vazba na objednávku, pokud šlo o výdej na e-shopu.
    /// </summary>
    public int? OrderId { get; set; }
    public Order? Order { get; set; }

    /// <summary>
    /// Textové vysvětlení pohybu (např. "Přesun zimních hraček z garáže do Hradce", "Inventurní manko - poškozený kus").
    /// </summary>
    public string Note { get; set; } = string.Empty;
}
