namespace Drevenka.Core.Enums;

/// <summary>
/// Stavy životního cyklu zákaznické objednávky.
/// </summary>
public enum OrderStatus
{
    /// <summary>
    /// Objednávka vytvořena, zásoby jsou ověřovány.
    /// </summary>
    Pending = 1,

    /// <summary>
    /// Objednávka schválena a zásoby jsou bezpečně zarezervovány (zboží nelze prodat jinému).
    /// </summary>
    Confirmed = 2,

    /// <summary>
    /// Objednávka byla fyzicky zabalena, odeslána ze skladu a zásoby byly trvale odepsány.
    /// </summary>
    Dispatched = 3,

    /// <summary>
    /// Objednávka byla zrušena, rezervace byly uvolněny zpět do volného prodeje.
    /// </summary>
    Cancelled = 4
}
