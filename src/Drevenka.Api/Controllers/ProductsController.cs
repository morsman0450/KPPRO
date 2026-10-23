using Drevenka.Core.Entities;
using Drevenka.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Drevenka.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    private readonly IRepository<Product> _productRepo;
    private readonly IRepository<Category> _categoryRepo;

    public ProductsController(IRepository<Product> productRepo, IRepository<Category> categoryRepo)
    {
        _productRepo = productRepo;
        _categoryRepo = categoryRepo;
    }

    /// <summary>
    /// Získá seznam všech produktů v nabídce včetně přiřazených kategorií.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var products = await _productRepo.GetAllAsync(cancellationToken);
        var result = products.Select(p => new
        {
            p.Id,
            p.Sku,
            p.Name,
            p.Description,
            p.PurchasePrice,
            p.SellingPrice,
            p.MinStockLevel,
            Categories = p.ProductCategories.Select(pc => new
            {
                pc.CategoryId,
                pc.Category?.Name
            })
        });

        return Ok(result);
    }

    /// <summary>
    /// Získá detail jednoho produktu podle ID.
    /// </summary>
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var product = await _productRepo.GetByIdAsync(id, cancellationToken);
        if (product == null)
        {
            return NotFound(new { message = $"Produkt s ID {id} nebyl nalezen." });
        }

        return Ok(new
        {
            product.Id,
            product.Sku,
            product.Name,
            product.Description,
            product.PurchasePrice,
            product.SellingPrice,
            product.MinStockLevel,
            Categories = product.ProductCategories.Select(pc => new
            {
                pc.CategoryId,
                pc.Category?.Name
            })
        });
    }

    /// <summary>
    /// Získá seznam všech dostupných kategorií zboží.
    /// </summary>
    [HttpGet("categories")]
    public async Task<IActionResult> GetCategories(CancellationToken cancellationToken)
    {
        var categories = await _categoryRepo.GetAllAsync(cancellationToken);
        return Ok(categories.Select(c => new { c.Id, c.Name, c.Description }));
    }
}
