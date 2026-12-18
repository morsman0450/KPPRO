using Drevenka.Core.DTOs;
using Drevenka.Core.Exceptions;
using Drevenka.Core.Entities;
using Drevenka.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Drevenka.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class StockController : ControllerBase
{
    private readonly IStockService _stockService;

    private readonly IRepository<Warehouse> _warehouses;

    public StockController(IStockService stockService, IRepository<Warehouse> warehouses)
    {
        _stockService = stockService;
        _warehouses = warehouses;
    }

    /// <summary>
    /// Získá celkový přehled stavu zásob všech produktů rozdělený po jednotlivých skladech.
    /// Zobrazuje Fyzické množství, Rezervované množství a Volně dostupné množství.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAllStockOverviews(CancellationToken cancellationToken)
    {
        var overviews = await _stockService.GetAllStockOverviewsAsync(cancellationToken);
        return Ok(overviews);
    }

    /// <summary>
    /// Získá detailní stav zásob pro konkrétní produkt po skladech.
    /// </summary>
    [HttpGet("product/{productId:int}")]
    public async Task<IActionResult> GetStockForProduct(int productId, CancellationToken cancellationToken)
    {
        try
        {
            var overview = await _stockService.GetStockOverviewForProductAsync(productId, cancellationToken);
            return Ok(overview);
        }
        catch (EntityNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Dashboard: Seznam produktů, jejichž zásoba klesla pod minimální doporučenou mez.
    /// Vrací doporučené množství k doobjednání (Požadavek klienta č. 7).
    /// </summary>
    [HttpGet("low-stock-alerts")]
    public async Task<IActionResult> GetLowStockAlerts(CancellationToken cancellationToken)
    {
        var alerts = await _stockService.GetLowStockAlertsAsync(cancellationToken);
        return Ok(alerts);
    }

    [HttpGet("warehouses")]
    public async Task<IActionResult> GetWarehouses(CancellationToken cancellationToken) =>
        Ok((await _warehouses.GetAllAsync(cancellationToken)).OrderBy(warehouse => warehouse.Id)
            .Select(warehouse => new { warehouse.Id, warehouse.Name, warehouse.Address, warehouse.IsActive }));

    [HttpPost("receipt")]
    public async Task<IActionResult> ReceiveStock([FromBody] ReceiveStockDto dto, CancellationToken cancellationToken)
    {
        await _stockService.ReceiveStockAsync(dto, cancellationToken);
        return Ok(new { message = "Příjem byl zaevidován a zásoba navýšena." });
    }

    /// <summary>
    /// Provede interní převod zboží mezi sklady (např. Třebechovice -> Hradec Králové).
    /// Pohyb se automaticky zaznamená do auditního deníku (Požadavek klienta č. 6).
    /// </summary>
    [HttpPost("transfer")]
    public async Task<IActionResult> TransferStock([FromBody] TransferStockDto dto, CancellationToken cancellationToken)
    {
        try
        {
            await _stockService.TransferStockAsync(dto, cancellationToken);
            return Ok(new { message = "Převod mezi sklady byl úspěšně zaevidován." });
        }
        catch (InsufficientStockException ex)
        {
            return BadRequest(new { error = "INSUFFICIENT_STOCK", message = ex.Message, ex.RequestedQuantity, ex.AvailableQuantity });
        }
        catch (EntityNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (DrevenkaException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Inventurní vyrovnání skladu. Srovná evidenci na skutečně napočítaný fyzický stav
    /// a zapíše auditní pohyb (manko nebo přebytek) s povinným zdůvodněním (Rozhodnutí č. 3).
    /// </summary>
    [HttpPost("inventory-adjustment")]
    public async Task<IActionResult> AdjustInventory([FromBody] InventoryAdjustmentDto dto, CancellationToken cancellationToken)
    {
        try
        {
            await _stockService.AdjustInventoryAsync(dto, cancellationToken);
            return Ok(new { message = "Inventurní stav byl úspěšně srovnán a zaevidován do deníku pohybů." });
        }
        catch (NegativeStockException ex)
        {
            return BadRequest(new { error = "NEGATIVE_STOCK", message = ex.Message });
        }
        catch (DrevenkaException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
