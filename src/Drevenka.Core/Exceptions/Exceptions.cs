namespace Drevenka.Core.Exceptions;

public class DrevenkaException : Exception
{
    public DrevenkaException(string message) : base(message) { }
}

public class InsufficientStockException : DrevenkaException
{
    public int ProductId { get; }
    public int RequestedQuantity { get; }
    public int AvailableQuantity { get; }

    public InsufficientStockException(int productId, int requestedQuantity, int availableQuantity)
        : base($"Nedostatečná skladová zásoba pro produkt ID {productId}. Požadováno: {requestedQuantity}, volně dostupné: {availableQuantity}.")
    {
        ProductId = productId;
        RequestedQuantity = requestedQuantity;
        AvailableQuantity = availableQuantity;
    }
}

public class NegativeStockException : DrevenkaException
{
    public NegativeStockException(string message) : base(message) { }
}

public class EntityNotFoundException : DrevenkaException
{
    public EntityNotFoundException(string entityName, object id)
        : base($"Entita '{entityName}' s identifikátorem '{id}' nebyla nalezena.") { }
}

public class InvalidOrderStateException : DrevenkaException
{
    public InvalidOrderStateException(string message) : base(message) { }
}
