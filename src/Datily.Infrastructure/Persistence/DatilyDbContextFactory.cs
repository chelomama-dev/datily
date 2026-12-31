using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Datily.Infrastructure.Persistence;

public sealed class DatilyDbContextFactory : IDesignTimeDbContextFactory<DatilyDbContext>
{
    private const string ApiUserSecretsId = "datily-api-0561e5d9-5a13-40ee-924a-9125ec65f04e";

    public DatilyDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("DATABASE_URL");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = TryReadUserSecret("DATABASE_URL");
        }

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = "Host=localhost;Database=datily;Username=postgres;Password=postgres";
        }

        var optionsBuilder = new DbContextOptionsBuilder<DatilyDbContext>();
        optionsBuilder.UseNpgsql(PostgresConnectionString.Normalize(connectionString));

        return new DatilyDbContext(optionsBuilder.Options);
    }

    private static string? TryReadUserSecret(string key)
    {
        // Match dotnet user-secrets storage path without taking a Configuration.UserSecrets dependency in Infrastructure.
        var baseDir = OperatingSystem.IsWindows()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "UserSecrets")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".microsoft", "usersecrets");

        var secretsPath = Path.Combine(baseDir, ApiUserSecretsId, "secrets.json");
        if (!File.Exists(secretsPath))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(secretsPath));
            return doc.RootElement.TryGetProperty(key, out var prop) ? prop.GetString() : null;
        }
        catch
        {
            return null;
        }
    }
}
