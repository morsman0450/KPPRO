using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Drevenka.Infrastructure.Data;

/// <summary>
/// Design-time továrna pro EF Core migrace (umožňuje spouštět 'dotnet ef migrations' nezávisle na běžícím webovém serveru).
/// </summary>
public class DrevenkaDbContextFactory : IDesignTimeDbContextFactory<DrevenkaDbContext>
{
    public DrevenkaDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<DrevenkaDbContext>();
        
        // Výchozí spojovací řetězec pro generování migrací
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Host=localhost;Database=drevenka_db;Username=postgres";
        
        optionsBuilder.UseNpgsql(connectionString, b => b.MigrationsAssembly("Drevenka.Infrastructure"));

        return new DrevenkaDbContext(optionsBuilder.Options);
    }
}
