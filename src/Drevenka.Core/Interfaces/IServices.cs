using Drevenka.Core.DTOs;
using Drevenka.Core.Entities;

namespace Drevenka.Core.Interfaces;

/// <summary>
/// Služba pro správu skladových zásob, převodů a inventur.
/// </summary>
public interface IStockService
{
    Task<ProductStockOverviewDto> GetStockOverviewForProductAsync(int productId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductStockOverviewDto>> GetAllStockOverviewsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<LowStockProductDto>> GetLowStockAlertsAsync(CancellationToken cancellationToken = default);
    Task ReceiveStockAsync(ReceiveStockDto dto, CancellationToken cancellationToken = default);
    Task TransferStockAsync(TransferStockDto dto, CancellationToken cancellationToken = default);
    Task AdjustInventoryAsync(InventoryAdjustmentDto dto, CancellationToken cancellationToken = default);
}

/// <summary>
/// Služba pro obsluhu objednávek, rezervací a expedice.
/// </summary>
public interface IOrderService
{
    Task<OrderResponseDto> CreateOrderAsync(CreateOrderDto dto, CancellationToken cancellationToken = default);
    Task<OrderResponseDto> UpdateOrderAsync(int orderId, CreateOrderDto dto, CancellationToken cancellationToken = default);
    Task<OrderResponseDto> DispatchOrderAsync(int orderId, CancellationToken cancellationToken = default);
    Task<OrderResponseDto> CancelOrderAsync(int orderId, CancellationToken cancellationToken = default);
    Task<OrderResponseDto> GetOrderByIdAsync(int orderId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OrderResponseDto>> GetAllOrdersAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Služba pro reporting (obraty podle kategorií a audit pohybů).
/// </summary>
public interface IReportingService
{
    Task<MonthlyRevenueDto> GetMonthlyRevenueAsync(int year, int month, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MonthlyRevenueByCategoryDto>> GetMonthlyRevenueByCategoryAsync(int year, int month, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StockMovement>> GetStockMovementsAsync(int? productId = null, int? warehouseId = null, CancellationToken cancellationToken = default);
}
