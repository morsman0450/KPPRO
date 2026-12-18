using Drevenka.Core.DTOs;
using Drevenka.Core.Entities;
using Drevenka.Core.Enums;
using Drevenka.Core.Exceptions;
using Drevenka.Core.Interfaces;

namespace Drevenka.Core.Services;

public class StockService(IRepository<Product> products, IRepository<Warehouse> warehouses, IRepository<StockItem> stock,
    IRepository<StockMovement> movements, IUnitOfWork unitOfWork) : IStockService
{
    public async Task<ProductStockOverviewDto> GetStockOverviewForProductAsync(int productId, CancellationToken cancellationToken = default)
    {
        var product = await products.GetByIdAsync(productId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Product), productId);
        var balances = await stock.FindAsync(item => item.ProductId == productId, cancellationToken);
        var locations = await warehouses.GetAllAsync(cancellationToken);
        return MapOverview(product, balances, locations);
    }

    public async Task<IReadOnlyList<ProductStockOverviewDto>> GetAllStockOverviewsAsync(CancellationToken cancellationToken = default)
    {
        var catalog = await products.GetAllAsync(cancellationToken);
        var balances = (await stock.GetAllAsync(cancellationToken)).ToLookup(item => item.ProductId);
        var locations = await warehouses.GetAllAsync(cancellationToken);
        return catalog.OrderBy(product => product.Name)
            .Select(product => MapOverview(product, balances[product.Id], locations)).ToList();
    }

    public async Task<IReadOnlyList<LowStockProductDto>> GetLowStockAlertsAsync(CancellationToken cancellationToken = default)
    {
        var overviews = await GetAllStockOverviewsAsync(cancellationToken);
        return overviews.Where(item => item.IsBelowMinStock)
            .Select(item => new LowStockProductDto(item.ProductId, item.Sku, item.ProductName, item.TotalPhysicalQuantity,
                item.MinStockLevel, item.MinStockLevel - item.TotalPhysicalQuantity))
            .OrderByDescending(item => item.RecommendedReorderQuantity).ToList();
    }

    public async Task ReceiveStockAsync(ReceiveStockDto dto, CancellationToken cancellationToken = default)
    {
        RequirePositiveQuantity(dto.Quantity);
        var note = ReadNote(dto.Note, "");
        if (note.Length == 0) throw new DrevenkaException("Zadejte důvod příjmu.");
        await RequireLocationAsync(dto.ProductId, dto.WarehouseId, cancellationToken);
        var balance = await FindBalanceAsync(dto.ProductId, dto.WarehouseId, cancellationToken);
        await SetPhysicalAsync(balance, dto.ProductId, dto.WarehouseId, AddToBalance(balance, dto.Quantity), cancellationToken);
        await RecordMovementAsync(dto.ProductId, null, dto.WarehouseId, MovementType.Receipt, dto.Quantity, note, cancellationToken);
    }

    public async Task TransferStockAsync(TransferStockDto dto, CancellationToken cancellationToken = default)
    {
        RequirePositiveQuantity(dto.Quantity);
        if (dto.SourceWarehouseId == dto.TargetWarehouseId)
            throw new DrevenkaException("Zdrojový a cílový sklad musí být různé.");
        var note = ReadNote(dto.Note, "Meziskladový převod");
        await RequireLocationAsync(dto.ProductId, dto.SourceWarehouseId, cancellationToken);
        await RequireLocationAsync(dto.ProductId, dto.TargetWarehouseId, cancellationToken);
        var source = await FindBalanceAsync(dto.ProductId, dto.SourceWarehouseId, cancellationToken);
        var available = source?.AvailableQuantity ?? 0;
        if (source == null || available < dto.Quantity)
            throw new InsufficientStockException(dto.ProductId, dto.Quantity, available);

        var target = await FindBalanceAsync(dto.ProductId, dto.TargetWarehouseId, cancellationToken);
        var targetQuantity = AddToBalance(target, dto.Quantity);
        await SetPhysicalAsync(source, dto.ProductId, dto.SourceWarehouseId, source.PhysicalQuantity - dto.Quantity, cancellationToken);
        await SetPhysicalAsync(target, dto.ProductId, dto.TargetWarehouseId, targetQuantity, cancellationToken);
        await RecordMovementAsync(dto.ProductId, dto.SourceWarehouseId, dto.TargetWarehouseId, MovementType.Transfer,
            dto.Quantity, note, cancellationToken);
    }

    public async Task AdjustInventoryAsync(InventoryAdjustmentDto dto, CancellationToken cancellationToken = default)
    {
        if (dto.ActualPhysicalQuantity < 0)
            throw new NegativeStockException("Fyzický stav při inventuře nesmí být záporný.");
        var note = ReadNote(dto.Reason, "");
        if (note.Length == 0) throw new DrevenkaException("Zadejte důvod inventurní korekce.");
        await RequireLocationAsync(dto.ProductId, dto.WarehouseId, cancellationToken);
        var balance = await FindBalanceAsync(dto.ProductId, dto.WarehouseId, cancellationToken);
        if (dto.ActualPhysicalQuantity < (balance?.ReservedQuantity ?? 0))
            throw new DrevenkaException($"Napočtený stav je nižší než počet rezervovaných kusů ({balance!.ReservedQuantity}). Nejprve upravte otevřené objednávky.");

        var difference = dto.ActualPhysicalQuantity - (balance?.PhysicalQuantity ?? 0);
        if (difference == 0) return;

        await SetPhysicalAsync(balance, dto.ProductId, dto.WarehouseId, dto.ActualPhysicalQuantity, cancellationToken);
        await RecordMovementAsync(dto.ProductId, difference < 0 ? dto.WarehouseId : null,
            difference > 0 ? dto.WarehouseId : null, difference > 0 ? MovementType.InventorySurplus : MovementType.InventoryLoss,
            Math.Abs(difference), note, cancellationToken);
    }

    private async Task RequireLocationAsync(int productId, int warehouseId, CancellationToken cancellationToken)
    {
        if (await products.GetByIdAsync(productId, cancellationToken) == null)
            throw new EntityNotFoundException(nameof(Product), productId);
        var location = await warehouses.GetByIdAsync(warehouseId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Warehouse), warehouseId);
        if (!location.IsActive) throw new DrevenkaException("Tento sklad je neaktivní.");
    }

    private async Task<StockItem?> FindBalanceAsync(int productId, int warehouseId, CancellationToken cancellationToken) =>
        (await stock.FindAsync(item => item.ProductId == productId && item.WarehouseId == warehouseId, cancellationToken)).SingleOrDefault();

    private async Task SetPhysicalAsync(StockItem? balance, int productId, int warehouseId, int quantity, CancellationToken cancellationToken)
    {
        if (balance == null)
        {
            await stock.AddAsync(new StockItem { ProductId = productId, WarehouseId = warehouseId, PhysicalQuantity = quantity },
                cancellationToken);
            return;
        }
        balance.PhysicalQuantity = quantity;
        stock.Update(balance);
    }

    private async Task RecordMovementAsync(int productId, int? source, int? target, MovementType type, int quantity,
        string note, CancellationToken cancellationToken)
    {
        await movements.AddAsync(new StockMovement
        {
            ProductId = productId, SourceWarehouseId = source, TargetWarehouseId = target, MovementType = type,
            Quantity = quantity, Note = note, Timestamp = DateTime.UtcNow
        }, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static void RequirePositiveQuantity(int quantity)
    {
        if (quantity <= 0) throw new DrevenkaException("Množství musí být větší než 0.");
    }

    private static int AddToBalance(StockItem? balance, int quantity)
    {
        var total = (long)(balance?.PhysicalQuantity ?? 0) + quantity;
        if (total > int.MaxValue) throw new DrevenkaException("Výsledné množství převyšuje povolený limit skladu.");
        return (int)total;
    }

    private static string ReadNote(string? input, string fallback)
    {
        var note = input?.Trim() ?? "";
        if (note.Length > 500) throw new DrevenkaException("Poznámka může mít nejvýše 500 znaků.");
        return note.Length == 0 ? fallback : note;
    }

    private static ProductStockOverviewDto MapOverview(Product product, IEnumerable<StockItem> balances, IReadOnlyList<Warehouse> locations)
    {
        var byWarehouse = balances.ToDictionary(balance => balance.WarehouseId);
        var rows = locations.OrderBy(location => location.Id).Select(location =>
        {
            var balance = byWarehouse.GetValueOrDefault(location.Id);
            return new WarehouseStockDto(location.Id, location.Name, balance?.PhysicalQuantity ?? 0,
                balance?.ReservedQuantity ?? 0, balance?.AvailableQuantity ?? 0);
        }).ToList();
        var physical = rows.Sum(row => (long)row.PhysicalQuantity);
        var reserved = rows.Sum(row => (long)row.ReservedQuantity);
        return new ProductStockOverviewDto(product.Id, product.Sku, product.Name, physical, reserved, physical - reserved,
            product.MinStockLevel, physical < product.MinStockLevel, rows);
    }
}
