namespace Research.Infrastructure.Persistence;

public static class TestDatabaseNameGuard
{
    private const string Prefix = "tradingbot_test_";

    public static void EnsureSafe(string databaseName)
    {
        if (string.IsNullOrWhiteSpace(databaseName) ||
            !databaseName.StartsWith(Prefix, StringComparison.Ordinal) ||
            databaseName.Length <= Prefix.Length ||
            databaseName.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '_'))
        {
            throw new ArgumentException(
                $"Test database names must start with '{Prefix}' and include a safe unique suffix.",
                nameof(databaseName));
        }
    }

    public static void EnsureLocalHost(string? host)
    {
        if (!StringComparer.OrdinalIgnoreCase.Equals(host, "localhost") &&
            !StringComparer.Ordinal.Equals(host, "127.0.0.1") &&
            !StringComparer.Ordinal.Equals(host, "::1"))
        {
            throw new ArgumentException("Integration-test administration is restricted to local PostgreSQL.", nameof(host));
        }
    }
}
