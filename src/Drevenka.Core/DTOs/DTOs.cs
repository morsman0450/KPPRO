namespace Drevenka.Core.DTOs;

public record CreateOrderItemDto(
    int ProductId,
    int Quantity,
    int? PreferredWarehouseId = null
);

public record CreateOrderDto(
    int CustomerId,
    List<CreateOrderItemDto> Items
);

public record OrderItemResponseDto(
    int Id,
    int ProductId,
    string ProductName,
    string Sku,
    int WarehouseId,
    string WarehouseName,
    int Quantity,
    decimal UnitPrice,
    decimal TotalPrice
);

public record OrderResponseDto(
    int Id,
    int CustomerId,
    string CustomerName,
    DateTime CreatedAt,
    string Status,
    decimal TotalAmount,
    List<OrderItemResponseDto> Items
);

public record TransferStockDto(
    int ProductId,
    int SourceWarehouseId,
    int TargetWarehouseId,
    int Quantity,
    string Note
);

public record InventoryAdjustmentDto(
    int ProductId,
    int WarehouseId,
    int ActualPhysicalQuantity,
    string Reason
);

public record WarehouseStockDto(
    int WarehouseId,
    string WarehouseName,
    int PhysicalQuantity,
    int ReservedQuantity,
    int AvailableQuantity
);

public record ProductStockOverviewDto(
    int ProductId,
    string Sku,
    string ProductName,
    int TotalPhysicalQuantity,
    int TotalReservedQuantity,
    int TotalAvailableQuantity,
    int MinStockLevel,
    bool IsBelowMinStock,
    List<WarehouseStockDto> WarehouseStocks
);

public record LowStockProductDto(
    int ProductId,
    string Sku,
    string Name,
    int CurrentPhysicalStock,
    int MinStockLevel,
    int RecommendedReorderQuantity
);

public record MonthlyRevenueByCategoryDto(
    int CategoryId,
    string CategoryName,
    int TotalItemsSold,
    decimal TotalRevenue
);
