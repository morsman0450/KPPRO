using Drevenka.Core.DTOs;
using Drevenka.Core.Entities;
using Drevenka.Core.Enums;
using Drevenka.Core.Exceptions;
using Drevenka.Core.Services;
using Drevenka.Infrastructure.Data;
using Drevenka.Infrastructure.Repositories;
using Drevenka.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Drevenka.Tests.Integration;

public sealed class PostgreSqlFactAttribute : FactAttribute
{
    public PostgreSqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DREVENKA_TEST_DB")))
            Skip = "Pro PostgreSQL integraci nastavte DREVENKA_TEST_DB podle README.";
    }
}

public class PostgresWorkflowTests
{
    [PostgreSqlFact]
    public async Task OrderAndAuditStayConsistentAcrossWarehousesAndConcurrentWrites()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("DREVENKA_TEST_DB"))
        {
            Database = $"drevenka_test_{Guid.NewGuid():N}"
        };
        var options = new DbContextOptionsBuilder<DrevenkaDbContext>().UseNpgsql(connection.ConnectionString).Options;
        await using var context = new DrevenkaDbContext(options);
        try
        {
            await context.Database.MigrateAsync();
            await DatabaseSeeder.SeedAsync(context);
            context.ChangeTracker.Clear();
            var customerId = await context.Customers.Select(customer => customer.Id).FirstAsync();
            var product = await context.Products.SingleAsync(item => item.Sku == "KACA-CERV");
            var initialPrice = product.SellingPrice;
            var stock = await context.StockItems.Where(item => item.ProductId == product.Id)
                .OrderBy(item => item.WarehouseId).ToListAsync();
            var centralStock = stock[0].PhysicalQuantity;
            var total = stock.Sum(item => item.PhysicalQuantity);
            var orderService = new OrderService(new Repository<Order>(context), new Repository<Customer>(context),
                new Repository<Product>(context), new Repository<StockItem>(context), new Repository<Warehouse>(context),
                new Repository<StockMovement>(context), new UnitOfWork(context));

            var order = await orderService.CreateOrderAsync(new CreateOrderDto(customerId, [new(product.Id, centralStock + 2)]));
            Assert.Equal(new[] { centralStock, 2 }, order.Items.OrderBy(item => item.WarehouseId).Select(item => item.Quantity));
            Assert.Equal(total, stock.Sum(item => item.PhysicalQuantity));
            await Assert.ThrowsAsync<InsufficientStockException>(() => orderService.CreateOrderAsync(
                new CreateOrderDto(customerId, [new(product.Id, total)])));
            Assert.Equal(centralStock + 2, stock.Sum(item => item.ReservedQuantity));

            product.SellingPrice += 100;
            await context.SaveChangesAsync();
            var edited = await orderService.UpdateOrderAsync(order.Id, new CreateOrderDto(customerId, [new(product.Id, centralStock + 1)]));
            Assert.Equal(initialPrice * (centralStock + 1), edited.TotalAmount);
            Assert.Equal(centralStock + 1, stock.Sum(item => item.ReservedQuantity));
            await orderService.DispatchOrderAsync(order.Id);
            Assert.Equal(total - centralStock - 1, stock.Sum(item => item.PhysicalQuantity));
            Assert.All(stock, item => Assert.Equal(0, item.ReservedQuantity));
            Assert.Equal(2, await context.StockMovements.CountAsync(item => item.OrderId == order.Id && item.MovementType == MovementType.Dispatch));
            await Assert.ThrowsAsync<InvalidOrderStateException>(() => orderService.UpdateOrderAsync(order.Id,
                new CreateOrderDto(customerId, [new(product.Id, 1)])));

            var reporting = new ReportingService(new Repository<Order>(context), new Repository<Category>(context),
                new Repository<StockMovement>(context));
            var localNow = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Europe/Prague");
            var report = await reporting.GetMonthlyRevenueAsync(localNow.Year, localNow.Month);
            Assert.True(report.TotalMonthlyRevenue >= edited.TotalAmount);
            Assert.True(report.Categories.Sum(category => category.TotalRevenue) > report.TotalMonthlyRevenue);

            await using var concurrent = new DrevenkaDbContext(options);
            var stale = await concurrent.StockItems.SingleAsync(item => item.Id == stock[1].Id);
            stock[1].ReservedQuantity = 1;
            await context.SaveChangesAsync();
            stale.ReservedQuantity = 2;
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => concurrent.SaveChangesAsync());

            var auditError = await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlAsync(
                $"DELETE FROM \"StockMovements\" WHERE \"OrderId\" = {order.Id}"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, auditError.SqlState);
            var stockError = await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlAsync(
                $"UPDATE \"StockItems\" SET \"ReservedQuantity\" = \"PhysicalQuantity\" + 1 WHERE \"Id\" = {stock[1].Id}"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, stockError.SqlState);
        }
        finally
        {
            await context.Database.EnsureDeletedAsync();
        }
    }
}
