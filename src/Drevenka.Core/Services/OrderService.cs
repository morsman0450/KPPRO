using Drevenka.Core.DTOs;
using Drevenka.Core.Entities;
using Drevenka.Core.Enums;
using Drevenka.Core.Exceptions;
using Drevenka.Core.Interfaces;

namespace Drevenka.Core.Services;

/// <summary>
/// Aplikační služba pro správu objednávek zákazníků, rezervace zásob a expedice.
/// </summary>
public class OrderService : IOrderService
{
    private readonly IRepository<Order> _orderRepo;
    private readonly IRepository<Customer> _customerRepo;
    private readonly IRepository<Product> _productRepo;
    private readonly IRepository<StockItem> _stockRepo;
    private readonly IRepository<Warehouse> _warehouseRepo;
    private readonly IRepository<StockMovement> _movementRepo;
    private readonly IUnitOfWork _unitOfWork;

    public OrderService(
        IRepository<Order> orderRepo,
        IRepository<Customer> customerRepo,
        IRepository<Product> productRepo,
        IRepository<StockItem> stockRepo,
        IRepository<Warehouse> warehouseRepo,
        IRepository<StockMovement> movementRepo,
        IUnitOfWork unitOfWork)
    {
        _orderRepo = orderRepo;
        _customerRepo = customerRepo;
        _productRepo = productRepo;
        _stockRepo = stockRepo;
        _warehouseRepo = warehouseRepo;
        _movementRepo = movementRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<OrderResponseDto> CreateOrderAsync(CreateOrderDto dto, CancellationToken cancellationToken = default)
    {
        var customer = await _customerRepo.GetByIdAsync(dto.CustomerId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Customer), dto.CustomerId);

        if (dto.Items == null || dto.Items.Count == 0)
        {
            throw new DrevenkaException("Objednávka musí obsahovat alespoň jednu položku.");
        }

        var order = new Order
        {
            CustomerId = customer.Id,
            Customer = customer,
            CreatedAt = DateTime.UtcNow,
            Status = OrderStatus.Confirmed,
            TotalAmount = 0
        };

        var orderItems = new List<OrderItem>();
        decimal runningTotal = 0;

        foreach (var itemDto in dto.Items)
        {
            if (itemDto.Quantity <= 0)
            {
                throw new DrevenkaException($"Počet kusů u položky produktu ID {itemDto.ProductId} musí být větší než 0.");
            }

            var product = await _productRepo.GetByIdAsync(itemDto.ProductId, cancellationToken)
                ?? throw new EntityNotFoundException(nameof(Product), itemDto.ProductId);

            var stocks = await _stockRepo.FindAsync(s => s.ProductId == itemDto.ProductId, cancellationToken);

            // Výběr skladu: preferovaný sklad, jinak první sklad s dostatkem volné zásoby
            StockItem? targetStock = null;
            if (itemDto.PreferredWarehouseId.HasValue)
            {
                targetStock = stocks.FirstOrDefault(s => s.WarehouseId == itemDto.PreferredWarehouseId.Value);
            }

            if (targetStock == null || targetStock.AvailableQuantity < itemDto.Quantity)
            {
                // Hledáme jiný sklad s dostatečnou volnou zásobou
                targetStock = stocks.FirstOrDefault(s => s.AvailableQuantity >= itemDto.Quantity);
            }

            // Pokud nikde není dostatek volné zásoby -> ODMÍTNUTÍ OBJEDNÁVKY (Požadavek klienta č. 4)
            if (targetStock == null || targetStock.AvailableQuantity < itemDto.Quantity)
            {
                var totalAvailableAcrossAll = stocks.Sum(s => s.AvailableQuantity);
                throw new InsufficientStockException(product.Id, itemDto.Quantity, totalAvailableAcrossAll);
            }

            // Vytvoření rezervace (zboží je zablokováno pro tuto objednávku)
            targetStock.ReservedQuantity += itemDto.Quantity;
            _stockRepo.Update(targetStock);

            // Fixace prodejní ceny v okamžiku prodeje (Neměnnost ceny v objednávce)
            var fixedUnitPrice = product.SellingPrice;
            var itemTotal = fixedUnitPrice * itemDto.Quantity;
            runningTotal += itemTotal;

            var orderItem = new OrderItem
            {
                Order = order,
                ProductId = product.Id,
                Product = product,
                WarehouseId = targetStock.WarehouseId,
                Quantity = itemDto.Quantity,
                UnitPrice = fixedUnitPrice
            };
            orderItems.Add(orderItem);
        }

        order.Items = orderItems;
        order.TotalAmount = runningTotal;

        await _orderRepo.AddAsync(order, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetOrderByIdAsync(order.Id, cancellationToken);
    }

    public async Task<OrderResponseDto> DispatchOrderAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var order = await _orderRepo.GetByIdAsync(orderId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Order), orderId);

        if (order.Status == OrderStatus.Dispatched)
        {
            throw new InvalidOrderStateException("Objednávka již byla dříve expedována.");
        }

        if (order.Status == OrderStatus.Cancelled)
        {
            throw new InvalidOrderStateException("Zrušenou objednávku nelze expedovat.");
        }

        // Fyzický odpis ze skladu a zápis do auditního deníku
        foreach (var item in order.Items)
        {
            var stock = (await _stockRepo.FindAsync(
                s => s.ProductId == item.ProductId && s.WarehouseId == item.WarehouseId, cancellationToken))
                .FirstOrDefault();

            if (stock == null)
            {
                throw new EntityNotFoundException(nameof(StockItem), $"{item.ProductId} na skladu {item.WarehouseId}");
            }

            if (stock.PhysicalQuantity < item.Quantity)
            {
                throw new NegativeStockException($"Fyzická zásoba na skladě nestačí pro expedici produktu ID {item.ProductId}.");
            }

            // Fyzický odpis a uvolnění rezervace
            stock.PhysicalQuantity -= item.Quantity;
            stock.ReservedQuantity -= item.Quantity;
            _stockRepo.Update(stock);

            // Neměnný zápis do knihy pohybů (audit ledger)
            var movement = new StockMovement
            {
                ProductId = item.ProductId,
                SourceWarehouseId = item.WarehouseId,
                TargetWarehouseId = null, // Výdej zákazníkovi
                MovementType = MovementType.Dispatch,
                Quantity = item.Quantity,
                OrderId = order.Id,
                Timestamp = DateTime.UtcNow,
                Note = $"Expedice objednávky #{order.Id}"
            };
            await _movementRepo.AddAsync(movement, cancellationToken);
        }

        order.Status = OrderStatus.Dispatched;
        _orderRepo.Update(order);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetOrderByIdAsync(order.Id, cancellationToken);
    }

    public async Task<OrderResponseDto> CancelOrderAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var order = await _orderRepo.GetByIdAsync(orderId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Order), orderId);

        if (order.Status == OrderStatus.Dispatched)
        {
            throw new InvalidOrderStateException("Již expedovanou objednávku nelze stornovat, je nutné provést vratku/reklamaci.");
        }

        if (order.Status == OrderStatus.Cancelled)
        {
            return await GetOrderByIdAsync(order.Id, cancellationToken);
        }

        // Uvolnění rezervací zpět do volného prodeje
        foreach (var item in order.Items)
        {
            var stock = (await _stockRepo.FindAsync(
                s => s.ProductId == item.ProductId && s.WarehouseId == item.WarehouseId, cancellationToken))
                .FirstOrDefault();

            if (stock != null)
            {
                stock.ReservedQuantity = Math.Max(0, stock.ReservedQuantity - item.Quantity);
                _stockRepo.Update(stock);
            }
        }

        order.Status = OrderStatus.Cancelled;
        _orderRepo.Update(order);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetOrderByIdAsync(order.Id, cancellationToken);
    }

    public async Task<OrderResponseDto> GetOrderByIdAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var order = await _orderRepo.GetByIdAsync(orderId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Order), orderId);

        var warehouses = await _warehouseRepo.GetAllAsync(cancellationToken);
        var warehouseMap = warehouses.ToDictionary(w => w.Id, w => w.Name);

        var itemDtos = order.Items.Select(i => new OrderItemResponseDto(
            i.Id,
            i.ProductId,
            i.Product?.Name ?? $"Produkt #{i.ProductId}",
            i.Product?.Sku ?? string.Empty,
            i.WarehouseId,
            warehouseMap.TryGetValue(i.WarehouseId, out var wName) ? wName : $"Sklad #{i.WarehouseId}",
            i.Quantity,
            i.UnitPrice,
            i.UnitPrice * i.Quantity
        )).ToList();

        return new OrderResponseDto(
            order.Id,
            order.CustomerId,
            order.Customer?.Name ?? $"Zákazník #{order.CustomerId}",
            order.CreatedAt,
            order.Status.ToString(),
            order.TotalAmount,
            itemDtos
        );
    }

    public async Task<IReadOnlyList<OrderResponseDto>> GetAllOrdersAsync(CancellationToken cancellationToken = default)
    {
        var orders = await _orderRepo.GetAllAsync(cancellationToken);
        var warehouses = await _warehouseRepo.GetAllAsync(cancellationToken);
        var warehouseMap = warehouses.ToDictionary(w => w.Id, w => w.Name);

        return orders.Select(order => new OrderResponseDto(
            order.Id,
            order.CustomerId,
            order.Customer?.Name ?? $"Zákazník #{order.CustomerId}",
            order.CreatedAt,
            order.Status.ToString(),
            order.TotalAmount,
            order.Items.Select(i => new OrderItemResponseDto(
                i.Id,
                i.ProductId,
                i.Product?.Name ?? $"Produkt #{i.ProductId}",
                i.Product?.Sku ?? string.Empty,
                i.WarehouseId,
                warehouseMap.TryGetValue(i.WarehouseId, out var wName) ? wName : $"Sklad #{i.WarehouseId}",
                i.Quantity,
                i.UnitPrice,
                i.UnitPrice * i.Quantity
            )).ToList()
        )).OrderByDescending(o => o.CreatedAt).ToList();
    }
}
