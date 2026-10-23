namespace Drevenka.Core.Enums;

/// <summary>
/// Typy skladových pohybů pro neměnný auditní deník (StockMovement).
/// </summary>
public enum MovementType
{
    /// <summary>
    /// Nákup od dodavatele / naskladnění nového zboží na sklad.
    /// </summary>
    Receipt = 1,

    /// <summary>
    /// Fyzický výdej zákazníkovi na základě expedované objednávky.
    /// </summary>
    Dispatch = 2,

    /// <summary>
    /// Interní přesun zboží mezi sklady (např. Třebechovice -> Hradec Králové).
    /// </summary>
    Transfer = 3,

    /// <summary>
    /// Inventurní korekce – manko (skutečný stav byl nižší než v evidenci).
    /// </summary>
    InventoryLoss = 4,

    /// <summary>
    /// Inventurní korekce – přebytek (skutečný stav byl vyšší než v evidenci).
    /// </summary>
    InventorySurplus = 5
}
