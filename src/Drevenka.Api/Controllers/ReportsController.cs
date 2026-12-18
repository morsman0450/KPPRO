using Drevenka.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Drevenka.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReportsController : ControllerBase
{
    private readonly IReportingService _reportingService;

    public ReportsController(IReportingService reportingService)
    {
        _reportingService = reportingService;
    }

    /// <summary>
    /// Měsíční obrat rozpadlý po kategoriích zboží.
    /// Zobrazuje, které kategorie generují jaké tržby a kolik kusů se v daném měsíci prodalo (Požadavek klienta č. 8).
    /// </summary>
    [HttpGet("monthly-revenue")]
    public async Task<IActionResult> GetMonthlyRevenue([FromQuery] int? year, [FromQuery] int? month, CancellationToken cancellationToken)
    {
        var now = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Europe/Prague");
        var targetYear = year ?? now.Year;
        var targetMonth = month ?? now.Month;

        var report = await _reportingService.GetMonthlyRevenueAsync(targetYear, targetMonth, cancellationToken);
        return Ok(new
        {
            year = targetYear,
            month = targetMonth,
            report.Categories,
            report.TotalMonthlyRevenue,
            report.TotalMonthlyItemsSold
        });
    }

    /// <summary>
    /// Dohledání pohybů zásob (audit ledger).
    /// Ke každému výdeji, příjmu, přesunu i inventuře zobrazuje zdrojový/cílový sklad, množství a čas (Požadavek klienta č. 5).
    /// </summary>
    [HttpGet("movements")]
    public async Task<IActionResult> GetMovements([FromQuery] int? productId, [FromQuery] int? warehouseId, CancellationToken cancellationToken)
    {
        var movements = await _reportingService.GetStockMovementsAsync(productId, warehouseId, cancellationToken);
        var result = movements.Select(m => new
        {
            m.Id,
            m.ProductId,
            ProductName = m.Product?.Name,
            ProductSku = m.Product?.Sku,
            m.SourceWarehouseId,
            SourceWarehouseName = m.SourceWarehouse?.Name,
            m.TargetWarehouseId,
            TargetWarehouseName = m.TargetWarehouse?.Name,
            MovementType = m.MovementType.ToString(),
            m.Quantity,
            m.Timestamp,
            m.OrderId,
            m.Note
        });

        return Ok(result);
    }
}
