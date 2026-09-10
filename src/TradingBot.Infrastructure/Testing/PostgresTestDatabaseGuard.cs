using System.Text.RegularExpressions;
using Npgsql;

namespace TradingBot.Infrastructure.Testing;

public static partial class PostgresTestDatabaseGuard
{
    private const string Prefix = "tradingbot_test_";

    public static string CreateDatabaseName() =>
        Prefix + Guid.NewGuid().ToString("N");

    public static void ValidateDatabaseName(string databaseName)
    {
        if (string.IsNullOrWhiteSpace(databaseName) || !SafeDatabaseName().IsMatch(databaseName))
        {
            throw new InvalidOperationException(
                $"Test database names must match '{Prefix}<lowercase letters, digits, or underscores>'.");
        }
    }

    public static void ValidateAdminConnection(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("An explicit PostgreSQL test-admin connection is required.");
        }

        NpgsqlConnectionStringBuilder builder;
        try
        {
            builder = new NpgsqlConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidOperationException("The PostgreSQL test-admin connection is invalid.", exception);
        }

        var hostIsLocal = builder.Host is "localhost" or "127.0.0.1" or "::1";
        if (!hostIsLocal || !string.Equals(builder.Database, "postgres", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Integration tests may connect only to a local PostgreSQL 'postgres' admin database.");
        }
    }

    [GeneratedRegex("^tradingbot_test_[a-z0-9_]+$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeDatabaseName();
}
