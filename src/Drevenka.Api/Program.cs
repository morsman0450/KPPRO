using Drevenka.Core.Exceptions;
using Drevenka.Core.Interfaces;
using Drevenka.Core.Services;
using Drevenka.Infrastructure.Data;
using Drevenka.Infrastructure.Repositories;
using Drevenka.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Nastavte ConnectionStrings__DefaultConnection.");

builder.Services.AddDbContext<DrevenkaDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<IStockService, StockService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IReportingService, ReportingService>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options => options.SwaggerDoc("v1", new()
{
    Title = "Dřevěnka – Skladový systém API",
    Version = "v1"
}));

var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<DrevenkaDbContext>();
    await context.Database.MigrateAsync();
    await using var transaction = await context.Database.BeginTransactionAsync();
    await DatabaseSeeder.SeedAsync(context);
    await transaction.CommitAsync();
}

app.Use(async (http, next) =>
{
    try
    {
        await next(http);
    }
    catch (DrevenkaException error)
    {
        http.Response.StatusCode = error is EntityNotFoundException ? 404 : 400;
        if (error is InsufficientStockException stock)
            await http.Response.WriteAsJsonAsync(new { error = "INSUFFICIENT_STOCK", message = error.Message,
                stock.ProductId, requested = stock.RequestedQuantity, available = stock.AvailableQuantity });
        else
            await http.Response.WriteAsJsonAsync(new { message = error.Message });
    }
    catch (DbUpdateConcurrencyException)
    {
        http.Response.StatusCode = 409;
        await http.Response.WriteAsJsonAsync(new { message = "Záznam mezitím změnil jiný uživatel. Obnovte údaje a zkuste akci znovu." });
    }
    catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
    {
        http.Response.StatusCode = 409;
        await http.Response.WriteAsJsonAsync(new { message = "Záznam už existuje nebo byl mezitím vytvořen. Obnovte údaje a zkuste akci znovu." });
    }
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseSwagger();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "Dřevěnka API v1"));
app.MapControllers();
app.Run();
