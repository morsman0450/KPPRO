using Drevenka.Core.DTOs;
using Drevenka.Core.Entities;
using Drevenka.Core.Exceptions;
using Drevenka.Core.Interfaces;

namespace Drevenka.Core.Services;

public class CatalogService(IRepository<Product> products, IRepository<Category> categories,
    IRepository<Customer> customers, IUnitOfWork unitOfWork)
{
    public async Task<Product> SaveProductAsync(int? id, ProductInputDto dto, CancellationToken cancellationToken)
    {
        var sku = dto.Sku.Trim().ToUpperInvariant();
        var name = dto.Name.Trim();
        if (sku.Length is < 1 or > 50 || name.Length is < 1 or > 200)
            throw new DrevenkaException("Zadejte název (max. 200 znaků) a SKU (max. 50 znaků).");
        if (!IsValidPrice(dto.PurchasePrice) || !IsValidPrice(dto.SellingPrice) || dto.MinStockLevel < 0)
            throw new DrevenkaException("Ceny a minimum musí být nezáporné. Ceny zadejte nejvýše na dvě desetinná místa.");
        if ((await products.FindAsync(product => product.Sku == sku && product.Id != id, cancellationToken)).Count > 0)
            throw new DrevenkaException($"SKU {sku} už existuje.");

        var categoryIds = dto.CategoryIds.Distinct().ToArray();
        var selectedCategories = await categories.FindAsync(category => categoryIds.Contains(category.Id), cancellationToken);
        if (selectedCategories.Count != categoryIds.Length)
            throw new DrevenkaException("Některá ze zadaných kategorií neexistuje.");

        var product = id.HasValue
            ? await products.GetByIdAsync(id.Value, cancellationToken) ?? throw new EntityNotFoundException(nameof(Product), id.Value)
            : new Product();
        product.Sku = sku;
        product.Name = name;
        product.Description = dto.Description?.Trim() ?? "";
        product.PurchasePrice = dto.PurchasePrice;
        product.SellingPrice = dto.SellingPrice;
        product.MinStockLevel = dto.MinStockLevel;
        foreach (var link in product.ProductCategories.Where(link => !categoryIds.Contains(link.CategoryId)).ToList())
            product.ProductCategories.Remove(link);
        foreach (var category in selectedCategories.Where(category => product.ProductCategories.All(link => link.CategoryId != category.Id)))
            product.ProductCategories.Add(new ProductCategory { Product = product, Category = category, CategoryId = category.Id });

        if (!id.HasValue) await products.AddAsync(product, cancellationToken);
        else products.Update(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return product;
    }

    public async Task<Category> CreateCategoryAsync(CategoryInputDto dto, CancellationToken cancellationToken)
    {
        var name = dto.Name.Trim();
        if (name.Length is < 1 or > 100)
            throw new DrevenkaException("Název kategorie musí mít 1 až 100 znaků.");
        var normalizedName = name.ToLowerInvariant();
        if ((await categories.FindAsync(category => category.Name.ToLower() == normalizedName, cancellationToken)).Count > 0)
            throw new DrevenkaException("Kategorie s tímto názvem už existuje.");
        var category = new Category { Name = name, Description = dto.Description?.Trim() ?? "" };
        await categories.AddAsync(category, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return category;
    }

    public async Task<Customer> SaveCustomerAsync(int? id, CustomerInputDto dto, CancellationToken cancellationToken)
    {
        var name = dto.Name.Trim();
        var email = dto.Email?.Trim() ?? "";
        var phone = dto.Phone?.Trim() ?? "";
        if (name.Length is < 1 or > 150 || email.Length > 150 || phone.Length > 50)
            throw new DrevenkaException("Zadejte jméno (max. 150 znaků), e-mail do 150 znaků a telefon do 50 znaků.");
        if (email.Length > 0 && !System.Net.Mail.MailAddress.TryCreate(email, out _))
            throw new DrevenkaException("Zadejte platnou e-mailovou adresu.");

        var customer = id.HasValue
            ? await customers.GetByIdAsync(id.Value, cancellationToken) ?? throw new EntityNotFoundException(nameof(Customer), id.Value)
            : new Customer();
        customer.Name = name;
        customer.Email = email;
        customer.Phone = phone;
        customer.Address = dto.Address?.Trim() ?? "";
        if (!id.HasValue) await customers.AddAsync(customer, cancellationToken);
        else customers.Update(customer);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return customer;
    }

    private static bool IsValidPrice(decimal price) =>
        price >= 0 && price < 10_000_000_000m && Math.Round(price, 2) == price;
}
