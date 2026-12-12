using DFGymCenter.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace DFGymCenter.Infrastructure.Persistence.Context;

/// <summary>
/// Resolves PostgreSQL connection strings from environment variables, configuration,
/// and local .env files (.env.local / .env), normalizing postgresql:// URIs for Npgsql.
/// </summary>
public static class PostgresConnectionStringResolver
{
    private const string LocalFallbackConnectionString =
        "Host=localhost;Port=5433;Database=DFGymCenterDb;Username=postgres;Password=postgres";

    /// <summary>
    /// Resolves the runtime application connection string, preferring explicit env overrides,
    /// then pooled Neon DATABASE_URL, then IConfiguration DefaultConnection.
    /// </summary>
    public static string ResolveAppConnectionString(IConfiguration? configuration = null)
    {
        var raw =
            GetNonEmptyEnv("ConnectionStrings__DefaultConnection")
            ?? GetSetting("DATABASE_URL", configuration)
            ?? GetSetting("DATABASE_URL_UNPOOLED", configuration)
            ?? GetNonEmpty(configuration?.GetConnectionString("DefaultConnection"))
            ?? LocalFallbackConnectionString;

        return NormalizeConnectionString(raw);
    }

    /// <summary>
    /// Resolves the direct/unpooled connection string used for schema migrations.
    /// </summary>
    public static string ResolveMigrationConnectionString(IConfiguration? configuration = null)
    {
        var raw =
            GetNonEmptyEnv("ConnectionStrings__DirectConnection")
            ?? GetNonEmptyEnv("ConnectionStrings__DefaultConnection")
            ?? GetSetting("DATABASE_URL_UNPOOLED", configuration)
            ?? GetSetting("DATABASE_URL", configuration)
            ?? GetNonEmpty(configuration?.GetConnectionString("DefaultConnection"))
            ?? LocalFallbackConnectionString;

        return NormalizeConnectionString(raw);
    }

    /// <summary>
    /// Returns true if the normalized connection string points to a local or Docker Postgres host.
    /// </summary>
    public static bool IsLocalHost(string connectionString)
    {
        try
        {
            var builder = new NpgsqlConnectionStringBuilder(NormalizeConnectionString(connectionString));
            var host = builder.Host?.Trim() ?? string.Empty;
            return host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                || host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase)
                || host.Equals("::1", StringComparison.OrdinalIgnoreCase)
                || host.Equals("postgres", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Converts a postgresql:// or postgres:// URI into an Npgsql key-value connection string.
    /// Key-value connection strings are returned unchanged.
    /// </summary>
    public static string NormalizeConnectionString(string raw)
    {
        var trimmed = raw.Trim();
        if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            return trimmed;
        }

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host
        };

        if (uri.Port > 0)
        {
            builder.Port = uri.Port;
        }

        var database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
        if (!string.IsNullOrWhiteSpace(database))
        {
            builder.Database = database;
        }

        ApplyUserInfo(builder, uri.UserInfo);
        ApplyQueryParameters(builder, uri.Query);

        return builder.ConnectionString;
    }

    private static void ApplyUserInfo(NpgsqlConnectionStringBuilder builder, string userInfo)
    {
        if (string.IsNullOrEmpty(userInfo))
        {
            return;
        }

        var separatorIndex = userInfo.IndexOf(':');
        if (separatorIndex < 0)
        {
            builder.Username = Uri.UnescapeDataString(userInfo);
            return;
        }

        builder.Username = Uri.UnescapeDataString(userInfo[..separatorIndex]);
        builder.Password = Uri.UnescapeDataString(userInfo[(separatorIndex + 1)..]);
    }

    private static void ApplyQueryParameters(NpgsqlConnectionStringBuilder builder, string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return;
        }

        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eqIndex = pair.IndexOf('=');
            var key = Uri.UnescapeDataString(eqIndex >= 0 ? pair[..eqIndex] : pair).Trim();
            var value = eqIndex >= 0 ? Uri.UnescapeDataString(pair[(eqIndex + 1)..]).Trim() : string.Empty;

            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(value))
            {
                continue;
            }

            switch (key.ToLowerInvariant())
            {
                case "sslmode":
                    if (Enum.TryParse<SslMode>(value.Replace("-", string.Empty), ignoreCase: true, out var sslMode))
                    {
                        builder.SslMode = sslMode;
                    }
                    break;
                case "channel_binding":
                    if (Enum.TryParse<ChannelBinding>(value.Replace("-", string.Empty), ignoreCase: true, out var channelBinding))
                    {
                        builder.ChannelBinding = channelBinding;
                    }
                    break;
                case "connect_timeout":
                    if (int.TryParse(value, out var timeout))
                    {
                        builder.Timeout = timeout;
                    }
                    break;
                case "application_name":
                    builder.ApplicationName = value;
                    break;
                case "options":
                    builder.Options = value;
                    break;
            }
        }
    }

    private static string? GetSetting(string key, IConfiguration? configuration)
    {
        return GetNonEmptyEnv(key)
            ?? GetNonEmpty(configuration?[key])
            ?? DotEnvLoader.TryGetValue(key);
    }

    private static string? GetNonEmptyEnv(string key) => GetNonEmpty(Environment.GetEnvironmentVariable(key));

    private static string? GetNonEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
