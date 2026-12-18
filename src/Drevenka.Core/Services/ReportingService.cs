using Drevenka.Core.DTOs;
using Drevenka.Core.Entities;
using Drevenka.Core.Enums;
using Drevenka.Core.Exceptions;
using Drevenka.Core.Interfaces;

namespace Drevenka.Core.Services;

public class ReportingService(IRepository<Order> orders, IRepository<Category> categories, IRepository<StockMovement> movements)
    : IReportingService
{
    private static readonly TimeZoneInfo BusinessTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Prague");

    public async Task<IReadOnlyList<MonthlyRevenueByCategoryDto>> GetMonthlyRevenueByCategoryAsync(
        int year, int month, CancellationToken cancellationToken = default) =>
        (await GetMonthlyRevenueAsync(year, month, cancellationToken)).Categories;

    public async Task<MonthlyRevenueDto> GetMonthlyRevenueAsync(int year, int month, CancellationToken cancellationToken = default)
    {
        if (year is < 2 or > 9998 || month is < 1 or > 12)
            throw new DrevenkaException("Zadejte platný rok a měsíc (1 až 12).");
        var localStart = new DateTime(year, month, 1);
        var start = TimeZoneInfo.ConvertTimeToUtc(localStart, BusinessTimeZone);
        var end = TimeZoneInfo.ConvertTimeToUtc(localStart.AddMonths(1), BusinessTimeZone);
        var dispatches = await movements.FindAsync(movement => movement.MovementType == MovementType.Dispatch
            && movement.OrderId != null && movement.Timestamp >= start && movement.Timestamp < end, cancellationToken);
        var orderIds = dispatches.Select(movement => movement.OrderId!.Value).Distinct().ToArray();
        var dispatchedOrders = await orders.FindAsync(order => orderIds.Contains(order.Id) && order.Status == OrderStatus.Dispatched,
            cancellationToken);
        var items = dispatchedOrders.SelectMany(order => order.Items).ToList();
        var categoryTotals = items.SelectMany(item => item.Product.ProductCategories.Select(link => new { link.CategoryId, Item = item }))
            .ToLookup(entry => entry.CategoryId, entry => entry.Item);
        var catalogCategories = await categories.GetAllAsync(cancellationToken);
        var report = catalogCategories.Select(category => new MonthlyRevenueByCategoryDto(category.Id, category.Name,
                categoryTotals[category.Id].Sum(item => (long)item.Quantity),
                categoryTotals[category.Id].Sum(item => item.Quantity * item.UnitPrice)))
            .OrderByDescending(category => category.TotalRevenue).ThenBy(category => category.CategoryName).ToList();
        var uncategorized = items.Where(item => item.Product.ProductCategories.Count == 0).ToList();
        if (uncategorized.Count > 0)
            report.Add(new MonthlyRevenueByCategoryDto(0, "Bez kategorie", uncategorized.Sum(item => (long)item.Quantity),
                uncategorized.Sum(item => item.Quantity * item.UnitPrice)));

        return new MonthlyRevenueDto(report, items.Sum(item => item.Quantity * item.UnitPrice), items.Sum(item => (long)item.Quantity));
    }

    public async Task<IReadOnlyList<StockMovement>> GetStockMovementsAsync(int? productId = null, int? warehouseId = null,
        CancellationToken cancellationToken = default)
    {
        var result = await movements.FindAsync(movement => (productId == null || movement.ProductId == productId)
            && (warehouseId == null || movement.SourceWarehouseId == warehouseId || movement.TargetWarehouseId == warehouseId),
            cancellationToken);
        return result.OrderByDescending(movement => movement.Timestamp).ThenByDescending(movement => movement.Id).ToList();
    }
}
