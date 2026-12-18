using Drevenka.Core.DTOs;
using Drevenka.Core.Exceptions;
using Drevenka.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Drevenka.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly IOrderService _orderService;

    public OrdersController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    /// <summary>
    /// Získá seznam všech objednávek zákazníků seřazený od nejnovějších.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var orders = await _orderService.GetAllOrdersAsync(cancellationToken);
        return Ok(orders);
    }

    /// <summary>
    /// Získá detail konkrétní objednávky včetně jednotlivých položek, skladů expedice a fixovaných cen.
    /// </summary>
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        try
        {
            var order = await _orderService.GetOrderByIdAsync(id, cancellationToken);
            return Ok(order);
        }
        catch (EntityNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Vytvoří novou zákaznickou objednávku.
    /// Systém automaticky ověří volné zásoby a okamžitě vytvoří rezervaci.
    /// Pokud není dostatek volných zásob, objednávka je okamžitě odmítnuta (Požadavek klienta č. 4).
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateOrder([FromBody] CreateOrderDto dto, CancellationToken cancellationToken)
    {
        try
        {
            var order = await _orderService.CreateOrderAsync(dto, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = order.Id }, order);
        }
        catch (InsufficientStockException ex)
        {
            // Přesně podle požadavku klienta: odmítnutí objednávky při nedostatku zásob
            return BadRequest(new
            {
                error = "INSUFFICIENT_STOCK",
                message = ex.Message,
                productId = ex.ProductId,
                requested = ex.RequestedQuantity,
                available = ex.AvailableQuantity
            });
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

    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateOrder(int id, [FromBody] CreateOrderDto dto, CancellationToken cancellationToken) =>
        Ok(await _orderService.UpdateOrderAsync(id, dto, cancellationToken));

    /// <summary>
    /// Provede expedici objednávky.
    /// Fyzicky odepíše zboží z regálů daného skladu a zapíše neměnný výdejový pohyb do auditního deníku (StockMovement).
    /// </summary>
    [HttpPost("{id:int}/dispatch")]
    public async Task<IActionResult> DispatchOrder(int id, CancellationToken cancellationToken)
    {
        try
        {
            var order = await _orderService.DispatchOrderAsync(id, cancellationToken);
            return Ok(new { message = $"Objednávka #{id} byla úspěšně expedována.", order });
        }
        catch (InvalidOrderStateException ex)
        {
            return BadRequest(new { error = "INVALID_STATE", message = ex.Message });
        }
        catch (EntityNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (NegativeStockException ex)
        {
            return BadRequest(new { error = "NEGATIVE_STOCK", message = ex.Message });
        }
    }

    /// <summary>
    /// Zruší objednávku před její expedicí a bezpečně uvolní blokované rezervace zpět do volného prodeje.
    /// </summary>
    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> CancelOrder(int id, CancellationToken cancellationToken)
    {
        try
        {
            var order = await _orderService.CancelOrderAsync(id, cancellationToken);
            return Ok(new { message = $"Objednávka #{id} byla zrušena a rezervace byly uvolněny.", order });
        }
        catch (InvalidOrderStateException ex)
        {
            return BadRequest(new { error = "INVALID_STATE", message = ex.Message });
        }
        catch (EntityNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }
}
