using Drevenka.Core.DTOs;
using Drevenka.Core.Entities;
using Drevenka.Core.Enums;
using Drevenka.Core.Interfaces;

namespace Drevenka.Core.Services;

/// <summary>
/// Aplikační služba pro manažerské přehledy (měsíční obraty po kategoriích a audit pohybů).
/// </summary>
public class ReportingService : IReportingService
{
    private readonly IRepository<Order> _orderRepo;
    private readonly IRepository<Category> _categoryRepo;
    private readonly IRepository<StockMovement> _movementRepo;

    public ReportingService(
        IRepository<Order> orderRepo,
        IRepository<Category> categoryRepo,
        IRepository<StockMovement> movementRepo)
    {
        _orderRepo = orderRepo;
        _categoryRepo = categoryRepo;
        _movementRepo = movementRepo;
    }

    public async Task<IReadOnlyList<MonthlyRevenueByCategoryDto>> GetMonthlyRevenueByCategoryAsync(int year, int month, CancellationToken cancellationToken = default)
    {
        var orders = await _orderRepo.GetAllAsync(cancellationToken);
        var categories = await _categoryRepo.GetAllAsync(cancellationToken);

        // Započítávají se pouze skutečně expedované/potvrzené objednávky z daného měsíce
        var monthlyOrders = orders
            .Where(o => o.CreatedAt.Year == year && o.CreatedAt.Month == month && o.Status == OrderStatus.Dispatched)
            .ToList();

        var categoryRevenue = categories.ToDictionary(
            c => c.Id,
            c => new { Category = c, TotalItems = 0, TotalAmount = 0m });

        var mutableRevenue = categories.ToDictionary(
            c => c.Id,
            c => new { Name = c.Name, Items = 0, Amount = 0m });

        var totals = new Dictionary<int, (string Name, int Items, decimal Amount)>();
        foreach (var c in categories)
        {
            totals[c.Id] = (c.Name, 0, 0m);
        }

        foreach (var order in monthlyOrders)
        {
            foreach (var item in order.Items)
            {
                if (item.Product?.ProductCategories != null)
                {
                    foreach (var pc in item.Product.ProductCategories)
                    {
                        if (totals.TryGetValue(pc.CategoryId, out var current))
                        {
                            totals[pc.CategoryId] = (
                                current.Name,
                                current.Items + item.Quantity,
                                current.Amount + (item.UnitPrice * item.Quantity)
                            );
                        }
                    }
                }
            }
        }

        return totals.Select(kv => new MonthlyRevenueByCategoryDto(
            kv.Key,
            kv.Value.Name,
            kv.Value.Items,
            kv.Value.Amount
        )).OrderByDescending(r => r.TotalRevenue).ToList();
    }

    public async Task<IReadOnlyList<StockMovement>> GetStockMovementsAsync(int? productId = null, int? warehouseId = null, CancellationToken cancellationToken = default)
    {
        var movements = await _movementRepo.GetAllAsync(cancellationToken);

        var query = movements.AsEnumerable();

        if (productId.HasValue)
        {
            query = query.Where(m => m.ProductId == productId.Value);
        }

        if (warehouseId.HasValue)
        {
            query = query.Where(m => m.SourceWarehouseId == warehouseId.Value || m.TargetWarehouseId == warehouseId.Value);
        }

        return query.OrderByDescending(m => m.Timestamp).ToList();
    }
}
