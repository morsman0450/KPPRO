using Drevenka.Core.DTOs;
using Drevenka.Core.Entities;
using Drevenka.Core.Interfaces;
using Drevenka.Core.Services;
using Microsoft.AspNetCore.Mvc;

namespace Drevenka.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CustomersController(IRepository<Customer> customers, CatalogService catalog) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        Ok((await customers.GetAllAsync(cancellationToken)).OrderBy(customer => customer.Name).Select(CustomerResponse));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var customer = await customers.GetByIdAsync(id, cancellationToken);
        return customer == null ? NotFound() : Ok(CustomerResponse(customer));
    }

    [HttpPost]
    public async Task<IActionResult> Create(CustomerInputDto input, CancellationToken cancellationToken)
    {
        var customer = await catalog.SaveCustomerAsync(null, input, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = customer.Id }, CustomerResponse(customer));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, CustomerInputDto input, CancellationToken cancellationToken) =>
        Ok(CustomerResponse(await catalog.SaveCustomerAsync(id, input, cancellationToken)));

    private static object CustomerResponse(Customer customer) => new
    {
        customer.Id, customer.Name, customer.Email, customer.Phone, customer.Address
    };
}
