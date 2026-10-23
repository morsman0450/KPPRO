using Drevenka.Core.Interfaces;
using Drevenka.Core.Services;
using Drevenka.Infrastructure.Data;
using Drevenka.Infrastructure.Repositories;
using Drevenka.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// 1. Databáze (PostgreSQL)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Host=localhost;Port=5432;Database=drevenka_db;Username=postgres;Password=postgres";

builder.Services.AddDbContext<DrevenkaDbContext>(options =>
    options.UseNpgsql(connectionString, b => b.MigrationsAssembly("Drevenka.Infrastructure")));

// 2. Registrace repozitářů a UnitOfWork
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

// 3. Registrace doménových služeb
builder.Services.AddScoped<IStockService, StockService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IReportingService, ReportingService>();

// 4. Kontrolery a Swagger UI
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "Dřevěnka s.r.o. - Skladový systém API",
        Version = "v1",
        Description = "Informační systém pro správu skladových zásob, rezervací a expedice malého e-shopu (PPRO semestrální projekt)"
    });
});

var app = builder.Build();

// 5. Automatická migrace a seedování dat při startu
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();
    try
    {
        var context = services.GetRequiredService<DrevenkaDbContext>();
        if (context.Database.IsRelational())
        {
            logger.LogInformation("Aplikuji databázové migrace...");
            await context.Database.MigrateAsync();
            logger.LogInformation("Migrace úspěšně dokončeny.");

            logger.LogInformation("Inicializuji výchozí syntetická testovací data...");
            await DatabaseSeeder.SeedAsync(context);
            logger.LogInformation("Syntetická data úspěšně nahrána.");
        }
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Automatická migrace/seed databáze byla přeskočena (databáze zatím neběží nebo je v offline režimu).");
    }
}

// 6. HTTP pipeline
if (app.Environment.IsDevelopment() || true) // Povoleno i pro Docker prostředí
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Dřevěnka API v1");
        c.RoutePrefix = "swagger";
    });
}

app.UseAuthorization();
app.MapControllers();

app.Run();
