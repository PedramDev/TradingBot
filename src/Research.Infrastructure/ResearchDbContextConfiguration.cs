using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Research.Infrastructure.Persistence;

public static class ResearchDbContextConfiguration
{
    public const string Schema = "research";
    public const string TradingBotConnectionEnvironmentVariable = "ConnectionStrings__TradingBotDb";

    public static DbContextOptionsBuilder<ResearchDbContext> Configure(
        DbContextOptionsBuilder<ResearchDbContext> optionsBuilder,
        string connectionString)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        return optionsBuilder.UseNpgsql(
            connectionString,
            npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", Schema));
    }

    public static DbContextOptionsBuilder<ResearchDbContext> ConfigureTradingBotDatabase(
        DbContextOptionsBuilder<ResearchDbContext> optionsBuilder)
    {
        var connectionString = Environment.GetEnvironmentVariable(TradingBotConnectionEnvironmentVariable)
            ?? throw new InvalidOperationException(
                $"Named connection string TradingBotDb is unavailable. Set {TradingBotConnectionEnvironmentVariable}.");
        var connection = new NpgsqlConnectionStringBuilder(connectionString);

        if (!string.Equals(connection.Database, "trading_bot", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"TradingBotDb must target the trading_bot database, but targets '{connection.Database}'.");
        }

        if (!string.IsNullOrWhiteSpace(connection.SearchPath))
        {
            throw new InvalidOperationException("TradingBotDb must not define Search Path; Research uses explicit EF schema mappings.");
        }

        return Configure(optionsBuilder, connection.ConnectionString);
    }
}
