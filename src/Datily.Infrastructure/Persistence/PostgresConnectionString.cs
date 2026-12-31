using Npgsql;

namespace Datily.Infrastructure.Persistence;

public static class PostgresConnectionString
{
    public static string Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var trimmed = raw.Trim();
        if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        var uri = new Uri(trimmed);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port <= 0 ? 5432 : uri.Port,
            Database = uri.AbsolutePath.TrimStart('/'),
        };

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            var sepIndex = uri.UserInfo.IndexOf(':');
            if (sepIndex >= 0)
            {
                builder.Username = Uri.UnescapeDataString(uri.UserInfo[..sepIndex]);
                builder.Password = Uri.UnescapeDataString(uri.UserInfo[(sepIndex + 1)..]);
            }
            else
            {
                builder.Username = Uri.UnescapeDataString(uri.UserInfo);
            }
        }

        var hasExplicitSslMode = false;
        if (!string.IsNullOrEmpty(uri.Query))
        {
            var query = uri.Query.TrimStart('?');
            foreach (var part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var eqIndex = part.IndexOf('=');
                if (eqIndex <= 0)
                {
                    continue;
                }

                var key = Uri.UnescapeDataString(part[..eqIndex]);
                var val = Uri.UnescapeDataString(part[(eqIndex + 1)..]);
                if (key.Equals("sslmode", StringComparison.OrdinalIgnoreCase) &&
                    Enum.TryParse<SslMode>(val, ignoreCase: true, out var sslMode))
                {
                    builder.SslMode = sslMode;
                    hasExplicitSslMode = true;
                }
            }
        }

        var isLocal = builder.Host is "localhost" or "127.0.0.1" or "::1";
        if (!isLocal && !hasExplicitSslMode)
        {
            builder.SslMode = SslMode.Require;
        }

        return builder.ConnectionString;
    }
}
