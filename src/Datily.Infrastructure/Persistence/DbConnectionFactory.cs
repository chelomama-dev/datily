using Datily.Application.Options;
using Npgsql;

namespace Datily.Infrastructure.Persistence;

public sealed class DbConnectionFactory(DatilyOptions options)
{
    public async Task<NpgsqlConnection> OpenConnectionAsync(CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(options.DatabaseUrl))
        {
            throw new InvalidOperationException("DATABASE_URL is not configured.");
        }

        var conn = new NpgsqlConnection(PostgresConnectionString.Normalize(options.DatabaseUrl));
        await conn.OpenAsync(ct);
        return conn;
    }
}
