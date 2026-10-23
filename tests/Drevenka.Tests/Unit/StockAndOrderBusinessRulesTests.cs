using Drevenka.Core.DTOs;
using Drevenka.Core.Entities;
using Drevenka.Core.Enums;
using Drevenka.Core.Exceptions;
using Drevenka.Core.Services;
using Drevenka.Infrastructure.Data;
using Drevenka.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Drevenka.Tests.Unit;

public class StockAndOrderBusinessRulesTests
{
    private DrevenkaDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<DrevenkaDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new DrevenkaDbContext(options);
    }

    [Fact]
    public void AvailableQuantity_ShouldBePhysicalMinusReserved()
    {
        // Arrange
        var stock = new StockItem
        {
            PhysicalQuantity = 20,
            ReservedQuantity = 7
        };

        // Act & Assert
        Assert.Equal(13, stock.AvailableQuantity);
    }

    [Fact]
    public async Task CreateOrder_WhenStockIsInsufficient_ShouldThrowInsufficientStockException()
    {
        // Arrange
        using var context = CreateInMemoryContext();
        var customer = new Customer { Name = "Jan Test", Email = "jan@test.cz" };
        var warehouse = new Warehouse { Name = "Hradec Králové" };
        var product = new Product { Sku = "KACA-01", Name = "Káča", SellingPrice = 100 };
        var stock = new StockItem
        {
            Product = product,
            Warehouse = warehouse,
            PhysicalQuantity = 5,
            ReservedQuantity = 2 // Dostupné pouze 3 ks
        };

        await context.Customers.AddAsync(customer);
        await context.Warehouses.AddAsync(warehouse);
        await context.Products.AddAsync(product);
        await context.StockItems.AddAsync(stock);
        await context.SaveChangesAsync();

        var unitOfWork = new UnitOfWork(context);
        var orderService = new OrderService(
            new Repository<Order>(context),
            new Repository<Customer>(context),
            new Repository<Product>(context),
            new Repository<StockItem>(context),
            new Repository<Warehouse>(context),
            new Repository<StockMovement>(context),
            unitOfWork);

        var orderDto = new CreateOrderDto(
            customer.Id,
            new List<CreateOrderItemDto>
            {
                new(product.Id, 5) // Požaduje 5, ale dostupné jsou jen 3!
            });

        // Act & Assert (Odmítnutí objednávky)
        await Assert.ThrowsAsync<InsufficientStockException>(() => orderService.CreateOrderAsync(orderDto));
    }

    [Fact]
    public async Task CreateOrder_WhenStockIsAvailable_ShouldReserveStockWithoutAlteringPhysicalStock()
    {
        // Arrange
        using var context = CreateInMemoryContext();
        var customer = new Customer { Name = "Jan Test", Email = "jan@test.cz" };
        var warehouse = new Warehouse { Name = "Hradec Králové" };
        var product = new Product { Sku = "KACA-01", Name = "Káča", SellingPrice = 100 };
        var stock = new StockItem
        {
            Product = product,
            Warehouse = warehouse,
            PhysicalQuantity = 10,
            ReservedQuantity = 0
        };

        await context.Customers.AddAsync(customer);
        await context.Warehouses.AddAsync(warehouse);
        await context.Products.AddAsync(product);
        await context.StockItems.AddAsync(stock);
        await context.SaveChangesAsync();

        var unitOfWork = new UnitOfWork(context);
        var orderService = new OrderService(
            new Repository<Order>(context),
            new Repository<Customer>(context),
            new Repository<Product>(context),
            new Repository<StockItem>(context),
            new Repository<Warehouse>(context),
            new Repository<StockMovement>(context),
            unitOfWork);

        var orderDto = new CreateOrderDto(
            customer.Id,
            new List<CreateOrderItemDto>
            {
                new(product.Id, 4)
            });

        // Act
        var result = await orderService.CreateOrderAsync(orderDto);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Confirmed", result.Status);
        Assert.Equal(400, result.TotalAmount);

        var updatedStock = await context.StockItems.FirstAsync(s => s.ProductId == product.Id);
        Assert.Equal(10, updatedStock.PhysicalQuantity); // Fyzicky stále leží ve skladu!
        Assert.Equal(4, updatedStock.ReservedQuantity);   // Zarezervováno
        Assert.Equal(6, updatedStock.AvailableQuantity);  // Volně zbývá 6
    }

    [Fact]
    public async Task OrderItem_ShouldPreserveFixedPrice_EvenWhenProductPriceChangesLater()
    {
        // Arrange
        using var context = CreateInMemoryContext();
        var customer = new Customer { Name = "Jan Test" };
        var warehouse = new Warehouse { Name = "Hradec" };
        var product = new Product { Sku = "KACA-01", Name = "Káča", SellingPrice = 150.00m };
        var stock = new StockItem { Product = product, Warehouse = warehouse, PhysicalQuantity = 10, ReservedQuantity = 0 };

        await context.Customers.AddAsync(customer);
        await context.Warehouses.AddAsync(warehouse);
        await context.Products.AddAsync(product);
        await context.StockItems.AddAsync(stock);
        await context.SaveChangesAsync();

        var unitOfWork = new UnitOfWork(context);
        var orderService = new OrderService(
            new Repository<Order>(context),
            new Repository<Customer>(context),
            new Repository<Product>(context),
            new Repository<StockItem>(context),
            new Repository<Warehouse>(context),
            new Repository<StockMovement>(context),
            unitOfWork);

        var orderDto = new CreateOrderDto(customer.Id, new List<CreateOrderItemDto> { new(product.Id, 2) });
        var order = await orderService.CreateOrderAsync(orderDto);

        // Act: Změníme ceník produktu na 299 Kč
        product.SellingPrice = 299.00m;
        context.Products.Update(product);
        await context.SaveChangesAsync();

        var storedOrder = await orderService.GetOrderByIdAsync(order.Id);

        // Assert: Cena v existující objednávce musí zůstat původních 150 Kč!
        Assert.Equal(300.00m, storedOrder.TotalAmount);
        Assert.Equal(150.00m, storedOrder.Items.First().UnitPrice);
    }

    [Fact]
    public async Task DispatchOrder_ShouldDeductPhysicalAndReserved_AndLogMovement()
    {
        // Arrange
        using var context = CreateInMemoryContext();
        var customer = new Customer { Name = "Jan Test" };
        var warehouse = new Warehouse { Name = "Hradec" };
        var product = new Product { Sku = "KACA-01", Name = "Káča", SellingPrice = 100 };
        var stock = new StockItem { Product = product, Warehouse = warehouse, PhysicalQuantity = 10, ReservedQuantity = 0 };

        await context.Customers.AddAsync(customer);
        await context.Warehouses.AddAsync(warehouse);
        await context.Products.AddAsync(product);
        await context.StockItems.AddAsync(stock);
        await context.SaveChangesAsync();

        var unitOfWork = new UnitOfWork(context);
        var orderService = new OrderService(
            new Repository<Order>(context),
            new Repository<Customer>(context),
            new Repository<Product>(context),
            new Repository<StockItem>(context),
            new Repository<Warehouse>(context),
            new Repository<StockMovement>(context),
            unitOfWork);

        var orderDto = new CreateOrderDto(customer.Id, new List<CreateOrderItemDto> { new(product.Id, 3) });
        var created = await orderService.CreateOrderAsync(orderDto);

        // Act: Expedice
        var dispatched = await orderService.DispatchOrderAsync(created.Id);

        // Assert
        Assert.Equal("Dispatched", dispatched.Status);

        var updatedStock = await context.StockItems.FirstAsync(s => s.ProductId == product.Id);
        Assert.Equal(7, updatedStock.PhysicalQuantity); // Fyzicky odepsáno
        Assert.Equal(0, updatedStock.ReservedQuantity); // Rezervace spotřebována
        Assert.Equal(7, updatedStock.AvailableQuantity);

        // Ověření auditního záznamu
        var movement = await context.StockMovements.FirstOrDefaultAsync(m => m.OrderId == created.Id);
        Assert.NotNull(movement);
        Assert.Equal(MovementType.Dispatch, movement.MovementType);
        Assert.Equal(3, movement.Quantity);
        Assert.Equal(warehouse.Id, movement.SourceWarehouseId);
        Assert.Null(movement.TargetWarehouseId); // Šlo zákazníkovi
    }

    [Fact]
    public async Task CancelOrder_ShouldReleaseReservations()
    {
        // Arrange
        using var context = CreateInMemoryContext();
        var customer = new Customer { Name = "Jan Test" };
        var warehouse = new Warehouse { Name = "Hradec" };
        var product = new Product { Sku = "KACA-01", Name = "Káča", SellingPrice = 100 };
        var stock = new StockItem { Product = product, Warehouse = warehouse, PhysicalQuantity = 10, ReservedQuantity = 0 };

        await context.Customers.AddAsync(customer);
        await context.Warehouses.AddAsync(warehouse);
        await context.Products.AddAsync(product);
        await context.StockItems.AddAsync(stock);
        await context.SaveChangesAsync();

        var unitOfWork = new UnitOfWork(context);
        var orderService = new OrderService(
            new Repository<Order>(context),
            new Repository<Customer>(context),
            new Repository<Product>(context),
            new Repository<StockItem>(context),
            new Repository<Warehouse>(context),
            new Repository<StockMovement>(context),
            unitOfWork);

        var orderDto = new CreateOrderDto(customer.Id, new List<CreateOrderItemDto> { new(product.Id, 4) });
        var created = await orderService.CreateOrderAsync(orderDto);

        // Act: Zrušení objednávky
        var cancelled = await orderService.CancelOrderAsync(created.Id);

        // Assert
        Assert.Equal("Cancelled", cancelled.Status);
        var updatedStock = await context.StockItems.FirstAsync(s => s.ProductId == product.Id);
        Assert.Equal(10, updatedStock.PhysicalQuantity);
        Assert.Equal(0, updatedStock.ReservedQuantity); // Rezervace byla uvolněna
        Assert.Equal(10, updatedStock.AvailableQuantity);
    }

    [Fact]
    public async Task TransferStock_ShouldMoveQuantityBetweenWarehouses_AndLogMovement()
    {
        // Arrange
        using var context = CreateInMemoryContext();
        var w1 = new Warehouse { Name = "Třebechovice (Garáž)" };
        var w2 = new Warehouse { Name = "Hradec Králové" };
        var product = new Product { Sku = "KACA-01", Name = "Káča" };
        var stock1 = new StockItem { Product = product, Warehouse = w1, PhysicalQuantity = 30, ReservedQuantity = 0 };
        var stock2 = new StockItem { Product = product, Warehouse = w2, PhysicalQuantity = 5, ReservedQuantity = 0 };

        await context.Warehouses.AddRangeAsync(w1, w2);
        await context.Products.AddAsync(product);
        await context.StockItems.AddRangeAsync(stock1, stock2);
        await context.SaveChangesAsync();

        var unitOfWork = new UnitOfWork(context);
        var stockService = new StockService(
            new Repository<Product>(context),
            new Repository<Warehouse>(context),
            new Repository<StockItem>(context),
            new Repository<StockMovement>(context),
            unitOfWork);

        // Act: Převod 10 ks z Garáže do Hradce
        await stockService.TransferStockAsync(new TransferStockDto(product.Id, w1.Id, w2.Id, 10, "Závoz na prodejnu"));

        // Assert
        var updated1 = await context.StockItems.FirstAsync(s => s.WarehouseId == w1.Id);
        var updated2 = await context.StockItems.FirstAsync(s => s.WarehouseId == w2.Id);

        Assert.Equal(20, updated1.PhysicalQuantity);
        Assert.Equal(15, updated2.PhysicalQuantity);

        var movement = await context.StockMovements.FirstOrDefaultAsync(m => m.MovementType == MovementType.Transfer);
        Assert.NotNull(movement);
        Assert.Equal(10, movement.Quantity);
        Assert.Equal(w1.Id, movement.SourceWarehouseId);
        Assert.Equal(w2.Id, movement.TargetWarehouseId);
    }
}
