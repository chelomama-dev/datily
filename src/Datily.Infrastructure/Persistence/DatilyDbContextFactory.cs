using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Datily.Infrastructure.Persistence;

public sealed class DatilyDbContextFactory : IDesignTimeDbContextFactory<DatilyDbContext>
{
    public DatilyDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("DATABASE_URL");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = "Host=localhost;Database=datily;Username=postgres;Password=postgres";
        }

        var optionsBuilder = new DbContextOptionsBuilder<DatilyDbContext>();
        optionsBuilder.UseNpgsql(connectionString);

        return new DatilyDbContext(optionsBuilder.Options);
    }
}
