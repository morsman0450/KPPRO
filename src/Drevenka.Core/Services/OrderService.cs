using Drevenka.Core.DTOs;
using Drevenka.Core.Entities;
using Drevenka.Core.Enums;
using Drevenka.Core.Exceptions;
using Drevenka.Core.Interfaces;

namespace Drevenka.Core.Services;

public class OrderService(
    IRepository<Order> orders,
    IRepository<Customer> customers,
    IRepository<Product> products,
    IRepository<StockItem> stock,
    IRepository<Warehouse> warehouses,
    IRepository<StockMovement> movements,
    IUnitOfWork unitOfWork) : IOrderService
{
    public async Task<OrderResponseDto> CreateOrderAsync(CreateOrderDto dto, CancellationToken cancellationToken = default)
    {
        var order = new Order { Status = OrderStatus.Confirmed };
        await SetOrderItemsAsync(order, dto, cancellationToken);
        await orders.AddAsync(order, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetOrderByIdAsync(order.Id, cancellationToken);
    }

    public async Task<OrderResponseDto> UpdateOrderAsync(int orderId, CreateOrderDto dto, CancellationToken cancellationToken = default)
    {
        var order = await FindOrderAsync(orderId, cancellationToken);
        RequireOpenOrder(order);
        await SetOrderItemsAsync(order, dto, cancellationToken);
        // Uloží se také verze objednávky, i když se změnilo pouze rozdělení položek.
        orders.Update(order);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetOrderByIdAsync(order.Id, cancellationToken);
    }

    private async Task SetOrderItemsAsync(Order order, CreateOrderDto dto, CancellationToken cancellationToken)
    {
        if (dto.Items is not { Count: > 0 } || dto.Items.Any(item => item == null || item.Quantity <= 0))
        {
            throw new DrevenkaException("Objednávka musí obsahovat alespoň jednu položku a každé množství musí být větší než 0.");
        }

        var customer = await customers.GetByIdAsync(dto.CustomerId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Customer), dto.CustomerId);
        var locations = await warehouses.GetAllAsync(cancellationToken);
        var warehousePriority = locations.Where(location => location.IsActive)
            .OrderByDescending(location => location.Name.Contains("Hradec", StringComparison.OrdinalIgnoreCase))
            .ThenBy(location => location.Id).Select(location => location.Id).ToList();

        var previousReservations = order.Items.GroupBy(item => (item.ProductId, item.WarehouseId))
            .ToDictionary(group => group.Key, group => group.Sum(item => item.Quantity));
        var previousPrices = order.Items.GroupBy(item => item.ProductId)
            .ToDictionary(group => group.Key, group => group.First().UnitPrice);
        var productIds = dto.Items.Select(item => item.ProductId).Concat(order.Items.Select(item => item.ProductId))
            .Distinct().ToArray();
        var balances = await stock.FindAsync(item => productIds.Contains(item.ProductId), cancellationToken);
        var plannedReservations = balances.ToDictionary(item => (item.ProductId, item.WarehouseId), item => item.ReservedQuantity);

        foreach (var (key, quantity) in previousReservations)
        {
            if (!plannedReservations.TryGetValue(key, out var reserved) || reserved < quantity)
                throw new InvalidOrderStateException("Objednávka nemá potřebné rezervace. Zkontrolujte skladovou evidenci.");
            plannedReservations[key] = reserved - quantity;
        }

        var newItems = new List<OrderItem>();
        foreach (var group in dto.Items.GroupBy(item => item.ProductId))
        {
            var product = await products.GetByIdAsync(group.Key, cancellationToken)
                ?? throw new EntityNotFoundException(nameof(Product), group.Key);
            var unitPrice = previousPrices.GetValueOrDefault(product.Id, product.SellingPrice);
            foreach (var request in group)
            {
                var candidates = balances.Where(item => item.ProductId == product.Id && warehousePriority.Contains(item.WarehouseId))
                    .OrderByDescending(item => item.WarehouseId == request.PreferredWarehouseId)
                    .ThenBy(item => warehousePriority.IndexOf(item.WarehouseId)).ToList();
                var remaining = request.Quantity;
                foreach (var item in candidates)
                {
                    var key = (item.ProductId, item.WarehouseId);
                    var quantity = Math.Min(remaining, item.PhysicalQuantity - plannedReservations[key]);
                    if (quantity == 0) continue;
                    plannedReservations[key] += quantity;
                    remaining -= quantity;
                    newItems.Add(new OrderItem
                    {
                        ProductId = product.Id,
                        WarehouseId = item.WarehouseId,
                        Quantity = quantity,
                        UnitPrice = unitPrice
                    });
                    if (remaining == 0) break;
                }
                if (remaining > 0)
                    throw new InsufficientStockException(product.Id, request.Quantity, request.Quantity - remaining);
            }
        }

        var total = newItems.Sum(item => item.Quantity * item.UnitPrice);
        if (total >= 10_000_000_000_000_000m) throw new DrevenkaException("Celková cena objednávky je příliš vysoká.");

        foreach (var item in balances)
        {
            var reserved = plannedReservations[(item.ProductId, item.WarehouseId)];
            if (reserved == item.ReservedQuantity) continue;
            item.ReservedQuantity = reserved;
            stock.Update(item);
        }

        order.CustomerId = customer.Id;
        order.Customer = customer;
        order.Items = newItems;
        order.TotalAmount = total;
    }

    public async Task<OrderResponseDto> DispatchOrderAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var order = await FindOrderAsync(orderId, cancellationToken);
        RequireOpenOrder(order);
        await ReleaseReservationsAsync(order, dispatch: true, cancellationToken);
        order.Status = OrderStatus.Dispatched;
        orders.Update(order);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetOrderByIdAsync(order.Id, cancellationToken);
    }

    public async Task<OrderResponseDto> CancelOrderAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var order = await FindOrderAsync(orderId, cancellationToken);
        if (order.Status != OrderStatus.Cancelled)
        {
            RequireOpenOrder(order);
            await ReleaseReservationsAsync(order, dispatch: false, cancellationToken);
            order.Status = OrderStatus.Cancelled;
            orders.Update(order);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        return await GetOrderByIdAsync(order.Id, cancellationToken);
    }

    private async Task ReleaseReservationsAsync(Order order, bool dispatch, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        foreach (var group in order.Items.GroupBy(item => (item.ProductId, item.WarehouseId)))
        {
            var (productId, warehouseId) = group.Key;
            var quantity = group.Sum(item => item.Quantity);
            var balance = (await stock.FindAsync(item => item.ProductId == productId && item.WarehouseId == warehouseId,
                cancellationToken)).SingleOrDefault();
            if (balance == null || balance.ReservedQuantity < quantity || balance.PhysicalQuantity < quantity)
                throw new InvalidOrderStateException("Objednávka nemá potřebné rezervace. Zkontrolujte skladovou evidenci.");

            balance.ReservedQuantity -= quantity;
            if (dispatch)
            {
                balance.PhysicalQuantity -= quantity;
                await movements.AddAsync(new StockMovement
                {
                    ProductId = productId,
                    SourceWarehouseId = warehouseId,
                    MovementType = MovementType.Dispatch,
                    Quantity = quantity,
                    OrderId = order.Id,
                    Timestamp = now,
                    Note = $"Expedice objednávky #{order.Id}"
                }, cancellationToken);
            }
            stock.Update(balance);
        }
    }

    private static void RequireOpenOrder(Order order)
    {
        if (order.Status is not (OrderStatus.Pending or OrderStatus.Confirmed))
            throw new InvalidOrderStateException("Změny lze provádět jen u otevřené objednávky.");
    }

    private async Task<Order> FindOrderAsync(int orderId, CancellationToken cancellationToken) =>
        await orders.GetByIdAsync(orderId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Order), orderId);

    public async Task<OrderResponseDto> GetOrderByIdAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var order = await FindOrderAsync(orderId, cancellationToken);
        var locations = await warehouses.GetAllAsync(cancellationToken);
        return MapOrder(order, locations.ToDictionary(location => location.Id, location => location.Name));
    }

    public async Task<IReadOnlyList<OrderResponseDto>> GetAllOrdersAsync(CancellationToken cancellationToken = default)
    {
        var storedOrders = await orders.GetAllAsync(cancellationToken);
        var locations = await warehouses.GetAllAsync(cancellationToken);
        var names = locations.ToDictionary(location => location.Id, location => location.Name);
        return storedOrders.OrderByDescending(order => order.CreatedAt).ThenByDescending(order => order.Id)
            .Select(order => MapOrder(order, names)).ToList();
    }

    private static OrderResponseDto MapOrder(Order order, Dictionary<int, string> warehouses) => new(
        order.Id, order.CustomerId, order.Customer?.Name ?? $"Zákazník #{order.CustomerId}", order.CreatedAt,
        order.Status.ToString(), order.TotalAmount,
        order.Items.OrderBy(item => item.Id).Select(item => new OrderItemResponseDto(
            item.Id, item.ProductId, item.Product?.Name ?? $"Produkt #{item.ProductId}", item.Product?.Sku ?? "",
            item.WarehouseId, warehouses.GetValueOrDefault(item.WarehouseId, $"Sklad #{item.WarehouseId}"),
            item.Quantity, item.UnitPrice, item.UnitPrice * item.Quantity)).ToList());
}
