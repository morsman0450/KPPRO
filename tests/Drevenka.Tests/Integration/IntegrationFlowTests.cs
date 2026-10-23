using Drevenka.Core.DTOs;
using Drevenka.Core.Entities;
using Drevenka.Core.Services;
using Drevenka.Infrastructure.Data;
using Drevenka.Infrastructure.Repositories;
using Drevenka.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Drevenka.Tests.Integration;

public class IntegrationFlowTests
{
    private DrevenkaDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<DrevenkaDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new DrevenkaDbContext(options);
    }

    [Fact]
    public async Task FullE2EFlow_SeedToOrderToDispatchToReporting_ShouldWorkSeamlessly()
    {
        // 1. Arrange & Seed
        using var context = CreateInMemoryContext();
        await DatabaseSeeder.SeedAsync(context);

        var productRepo = new Repository<Product>(context);
        var warehouseRepo = new Repository<Warehouse>(context);
        var stockRepo = new Repository<StockItem>(context);
        var customerRepo = new Repository<Customer>(context);
        var orderRepo = new Repository<Order>(context);
        var movementRepo = new Repository<StockMovement>(context);
        var categoryRepo = new Repository<Category>(context);
        var unitOfWork = new UnitOfWork(context);

        var orderService = new OrderService(
            orderRepo, customerRepo, productRepo, stockRepo, warehouseRepo, movementRepo, unitOfWork);

        var reportingService = new ReportingService(orderRepo, categoryRepo, movementRepo);

        var customer = await customerRepo.GetAllAsync();
        var products = await productRepo.GetAllAsync();

        var pKaca = products.First(p => p.Sku == "KACA-CERV");
        var pKostky = products.First(p => p.Sku == "KOSTKY-50");

        // 2. Act: Vytvoření objednávky
        var orderDto = new CreateOrderDto(
            customer.First().Id,
            new List<CreateOrderItemDto>
            {
                new(pKaca.Id, 3),
                new(pKostky.Id, 2)
            });

        var createdOrder = await orderService.CreateOrderAsync(orderDto);
        Assert.NotNull(createdOrder);
        Assert.Equal("Confirmed", createdOrder.Status);

        // 3. Act: Expedice objednávky
        var dispatchedOrder = await orderService.DispatchOrderAsync(createdOrder.Id);
        Assert.Equal("Dispatched", dispatchedOrder.Status);

        // 4. Assert: Manažerský reporting obratu po kategoriích
        var currentYear = DateTime.UtcNow.Year;
        var currentMonth = DateTime.UtcNow.Month;
        var monthlyRevenue = await reportingService.GetMonthlyRevenueByCategoryAsync(currentYear, currentMonth);

        Assert.NotEmpty(monthlyRevenue);
        // Káča i kostky patří do "Pro batolata" a "Dárky do 500 Kč"
        var batolataRev = monthlyRevenue.FirstOrDefault(r => r.CategoryName == "Pro batolata");
        Assert.NotNull(batolataRev);
        Assert.True(batolataRev.TotalRevenue > 0);
        Assert.True(batolataRev.TotalItemsSold >= 5);

        // 5. Assert: Auditní historie pohybů (obsahuje počáteční příjem i expedici)
        var allMovements = await reportingService.GetStockMovementsAsync();
        Assert.Contains(allMovements, m => m.OrderId == createdOrder.Id);
    }
}
