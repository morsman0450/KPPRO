namespace Drevenka.Core.Entities;

/// <summary>
/// Zákazník e-shopu. Záznam se v systému nikdy nemaže kvůli dohledatelnosti a reklamacím.
/// </summary>
public class Customer
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;

    public ICollection<Order> Orders { get; set; } = new List<Order>();
}
