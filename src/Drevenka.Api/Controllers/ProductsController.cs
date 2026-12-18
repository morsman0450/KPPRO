using Drevenka.Core.DTOs;
using Drevenka.Core.Entities;
using Drevenka.Core.Interfaces;
using Drevenka.Core.Services;
using Microsoft.AspNetCore.Mvc;

namespace Drevenka.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController(IRepository<Product> products, IRepository<Category> categories, CatalogService catalog) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        Ok((await products.GetAllAsync(cancellationToken)).OrderBy(product => product.Name).Select(ProductResponse));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(id, cancellationToken);
        return product == null ? NotFound(new { message = $"Produkt s ID {id} nebyl nalezen." }) : Ok(ProductResponse(product));
    }

    [HttpPost]
    public async Task<IActionResult> Create(ProductInputDto input, CancellationToken cancellationToken)
    {
        var product = await catalog.SaveProductAsync(null, input, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = product.Id }, ProductResponse(product));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, ProductInputDto input, CancellationToken cancellationToken) =>
        Ok(ProductResponse(await catalog.SaveProductAsync(id, input, cancellationToken)));

    [HttpGet("categories")]
    public async Task<IActionResult> GetCategories(CancellationToken cancellationToken) =>
        Ok((await categories.GetAllAsync(cancellationToken)).OrderBy(category => category.Name)
            .Select(category => new { category.Id, category.Name, category.Description }));

    [HttpPost("categories")]
    public async Task<IActionResult> CreateCategory(CategoryInputDto input, CancellationToken cancellationToken)
    {
        var category = await catalog.CreateCategoryAsync(input, cancellationToken);
        return StatusCode(201, new { category.Id, category.Name, category.Description });
    }

    private static object ProductResponse(Product product) => new
    {
        product.Id, product.Sku, product.Name, product.Description, product.PurchasePrice, product.SellingPrice,
        product.MinStockLevel,
        Categories = product.ProductCategories.Select(link => new { link.CategoryId, link.Category.Name })
    };
}
