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
    long TotalPhysicalQuantity,
    long TotalReservedQuantity,
    long TotalAvailableQuantity,
    int MinStockLevel,
    bool IsBelowMinStock,
    List<WarehouseStockDto> WarehouseStocks
);

public record LowStockProductDto(
    int ProductId,
    string Sku,
    string Name,
    long CurrentPhysicalStock,
    int MinStockLevel,
    long RecommendedReorderQuantity
);

public record MonthlyRevenueByCategoryDto(
    int CategoryId,
    string CategoryName,
    long TotalItemsSold,
    decimal TotalRevenue
);

public record ReceiveStockDto(int ProductId, int WarehouseId, int Quantity, string Note);

public record ProductInputDto(string Sku, string Name, string? Description, decimal PurchasePrice,
    decimal SellingPrice, int MinStockLevel, IReadOnlyList<int> CategoryIds);

public record CategoryInputDto(string Name, string? Description);

public record CustomerInputDto(string Name, string? Email, string? Phone, string? Address);

public record MonthlyRevenueDto(IReadOnlyList<MonthlyRevenueByCategoryDto> Categories, decimal TotalMonthlyRevenue,
    long TotalMonthlyItemsSold);
