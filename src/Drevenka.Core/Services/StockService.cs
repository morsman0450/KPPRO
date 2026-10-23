using Drevenka.Core.DTOs;
using Drevenka.Core.Entities;
using Drevenka.Core.Enums;
using Drevenka.Core.Exceptions;
using Drevenka.Core.Interfaces;

namespace Drevenka.Core.Services;

/// <summary>
/// Aplikační služba pro správu zásob, převodů a inventurních vyrovnání.
/// </summary>
public class StockService : IStockService
{
    private readonly IRepository<Product> _productRepo;
    private readonly IRepository<Warehouse> _warehouseRepo;
    private readonly IRepository<StockItem> _stockRepo;
    private readonly IRepository<StockMovement> _movementRepo;
    private readonly IUnitOfWork _unitOfWork;

    public StockService(
        IRepository<Product> productRepo,
        IRepository<Warehouse> warehouseRepo,
        IRepository<StockItem> stockRepo,
        IRepository<StockMovement> movementRepo,
        IUnitOfWork unitOfWork)
    {
        _productRepo = productRepo;
        _warehouseRepo = warehouseRepo;
        _stockRepo = stockRepo;
        _movementRepo = movementRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<ProductStockOverviewDto> GetStockOverviewForProductAsync(int productId, CancellationToken cancellationToken = default)
    {
        var product = await _productRepo.GetByIdAsync(productId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Product), productId);

        var stockItems = await _stockRepo.FindAsync(s => s.ProductId == productId, cancellationToken);
        var warehouses = await _warehouseRepo.GetAllAsync(cancellationToken);
        var warehouseMap = warehouses.ToDictionary(w => w.Id, w => w.Name);

        var warehouseDtos = stockItems.Select(s => new WarehouseStockDto(
            s.WarehouseId,
            warehouseMap.TryGetValue(s.WarehouseId, out var name) ? name : $"Sklad #{s.WarehouseId}",
            s.PhysicalQuantity,
            s.ReservedQuantity,
            s.AvailableQuantity
        )).ToList();

        var totalPhysical = stockItems.Sum(s => s.PhysicalQuantity);
        var totalReserved = stockItems.Sum(s => s.ReservedQuantity);
        var totalAvailable = totalPhysical - totalReserved;

        return new ProductStockOverviewDto(
            product.Id,
            product.Sku,
            product.Name,
            totalPhysical,
            totalReserved,
            totalAvailable,
            product.MinStockLevel,
            totalPhysical < product.MinStockLevel,
            warehouseDtos
        );
    }

    public async Task<IReadOnlyList<ProductStockOverviewDto>> GetAllStockOverviewsAsync(CancellationToken cancellationToken = default)
    {
        var products = await _productRepo.GetAllAsync(cancellationToken);
        var stockItems = await _stockRepo.GetAllAsync(cancellationToken);
        var warehouses = await _warehouseRepo.GetAllAsync(cancellationToken);
        var warehouseMap = warehouses.ToDictionary(w => w.Id, w => w.Name);

        var stockByProduct = stockItems.GroupBy(s => s.ProductId).ToDictionary(g => g.Key, g => g.ToList());

        var result = new List<ProductStockOverviewDto>();
        foreach (var product in products)
        {
            var items = stockByProduct.TryGetValue(product.Id, out var list) ? list : new List<StockItem>();
            var warehouseDtos = items.Select(s => new WarehouseStockDto(
                s.WarehouseId,
                warehouseMap.TryGetValue(s.WarehouseId, out var name) ? name : $"Sklad #{s.WarehouseId}",
                s.PhysicalQuantity,
                s.ReservedQuantity,
                s.AvailableQuantity
            )).ToList();

            var totalPhysical = items.Sum(s => s.PhysicalQuantity);
            var totalReserved = items.Sum(s => s.ReservedQuantity);

            result.Add(new ProductStockOverviewDto(
                product.Id,
                product.Sku,
                product.Name,
                totalPhysical,
                totalReserved,
                totalPhysical - totalReserved,
                product.MinStockLevel,
                totalPhysical < product.MinStockLevel,
                warehouseDtos
            ));
        }

        return result;
    }

    public async Task<IReadOnlyList<LowStockProductDto>> GetLowStockAlertsAsync(CancellationToken cancellationToken = default)
    {
        var products = await _productRepo.GetAllAsync(cancellationToken);
        var stockItems = await _stockRepo.GetAllAsync(cancellationToken);

        var physicalByProduct = stockItems
            .GroupBy(s => s.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(s => s.PhysicalQuantity));

        var alerts = new List<LowStockProductDto>();
        foreach (var product in products)
        {
            var physical = physicalByProduct.TryGetValue(product.Id, out var qty) ? qty : 0;
            if (physical < product.MinStockLevel)
            {
                var recommendedReorder = (product.MinStockLevel * 2) - physical;
                alerts.Add(new LowStockProductDto(
                    product.Id,
                    product.Sku,
                    product.Name,
                    physical,
                    product.MinStockLevel,
                    recommendedReorder > 0 ? recommendedReorder : 10
                ));
            }
        }

        return alerts;
    }

    public async Task TransferStockAsync(TransferStockDto dto, CancellationToken cancellationToken = default)
    {
        if (dto.Quantity <= 0)
        {
            throw new DrevenkaException("Převáděné množství musí být větší než 0.");
        }

        if (dto.SourceWarehouseId == dto.TargetWarehouseId)
        {
            throw new DrevenkaException("Zdrojový a cílový sklad musí být různé.");
        }

        var sourceStock = (await _stockRepo.FindAsync(
            s => s.ProductId == dto.ProductId && s.WarehouseId == dto.SourceWarehouseId, cancellationToken))
            .FirstOrDefault() ?? throw new EntityNotFoundException(nameof(StockItem), $"{dto.ProductId} na skladu {dto.SourceWarehouseId}");

        if (sourceStock.AvailableQuantity < dto.Quantity)
        {
            throw new InsufficientStockException(dto.ProductId, dto.Quantity, sourceStock.AvailableQuantity);
        }

        var targetStock = (await _stockRepo.FindAsync(
            s => s.ProductId == dto.ProductId && s.WarehouseId == dto.TargetWarehouseId, cancellationToken))
            .FirstOrDefault();

        if (targetStock == null)
        {
            targetStock = new StockItem
            {
                ProductId = dto.ProductId,
                WarehouseId = dto.TargetWarehouseId,
                PhysicalQuantity = 0,
                ReservedQuantity = 0
            };
            await _stockRepo.AddAsync(targetStock, cancellationToken);
        }

        // Provedení převodu
        sourceStock.PhysicalQuantity -= dto.Quantity;
        targetStock.PhysicalQuantity += dto.Quantity;

        _stockRepo.Update(sourceStock);
        _stockRepo.Update(targetStock);

        // Zápis do auditního deníku
        var movement = new StockMovement
        {
            ProductId = dto.ProductId,
            SourceWarehouseId = dto.SourceWarehouseId,
            TargetWarehouseId = dto.TargetWarehouseId,
            MovementType = MovementType.Transfer,
            Quantity = dto.Quantity,
            Timestamp = DateTime.UtcNow,
            Note = string.IsNullOrWhiteSpace(dto.Note) ? "Meziskladový převod" : dto.Note
        };
        await _movementRepo.AddAsync(movement, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task AdjustInventoryAsync(InventoryAdjustmentDto dto, CancellationToken cancellationToken = default)
    {
        if (dto.ActualPhysicalQuantity < 0)
        {
            throw new NegativeStockException("Fyzický stav při inventuře nesmí být záporný.");
        }

        var stock = (await _stockRepo.FindAsync(
            s => s.ProductId == dto.ProductId && s.WarehouseId == dto.WarehouseId, cancellationToken))
            .FirstOrDefault();

        if (stock == null)
        {
            stock = new StockItem
            {
                ProductId = dto.ProductId,
                WarehouseId = dto.WarehouseId,
                PhysicalQuantity = 0,
                ReservedQuantity = 0
            };
            await _stockRepo.AddAsync(stock, cancellationToken);
        }

        var difference = dto.ActualPhysicalQuantity - stock.PhysicalQuantity;
        if (difference == 0)
        {
            return; // Stav sedí přesně, netřeba korekce
        }

        if (dto.ActualPhysicalQuantity < stock.ReservedQuantity)
        {
            throw new DrevenkaException(
                $"Inventurní stav ({dto.ActualPhysicalQuantity}) nemůže být nižší než aktuální rezervace ({stock.ReservedQuantity}) pro otevřené objednávky.");
        }

        var movementType = difference > 0 ? MovementType.InventorySurplus : MovementType.InventoryLoss;
        var absDifference = Math.Abs(difference);

        stock.PhysicalQuantity = dto.ActualPhysicalQuantity;
        _stockRepo.Update(stock);

        var movement = new StockMovement
        {
            ProductId = dto.ProductId,
            SourceWarehouseId = difference < 0 ? dto.WarehouseId : null,
            TargetWarehouseId = difference > 0 ? dto.WarehouseId : null,
            MovementType = movementType,
            Quantity = absDifference,
            Timestamp = DateTime.UtcNow,
            Note = $"Inventurní korekce: {dto.Reason}"
        };
        await _movementRepo.AddAsync(movement, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
