using Microsoft.EntityFrameworkCore;
using Npgsql;
using TradingBot.Infrastructure.Persistence;
using TradingBot.Infrastructure.Testing;

namespace TradingBot.IntegrationTests.Persistence;

public sealed class PostgresDatabaseHarness : IAsyncDisposable
{
    private readonly string _adminConnectionString;
    private bool _databaseCreated;

    public PostgresDatabaseHarness(string adminConnectionString)
    {
        PostgresTestDatabaseGuard.ValidateAdminConnection(adminConnectionString);
        _adminConnectionString = adminConnectionString;
        DatabaseName = PostgresTestDatabaseGuard.CreateDatabaseName();

        var databaseBuilder = new NpgsqlConnectionStringBuilder(adminConnectionString)
        {
            Database = DatabaseName,
            Pooling = false,
            IncludeErrorDetail = false,
        };
        DatabaseConnectionString = databaseBuilder.ConnectionString;
    }

    public string DatabaseName { get; }

    public string DatabaseConnectionString { get; }

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        if (_databaseCreated)
        {
            throw new InvalidOperationException("The isolated PostgreSQL database is already initialized.");
        }

        PostgresTestDatabaseGuard.ValidateDatabaseName(DatabaseName);
        try
        {
            await ExecuteAdminCommandAsync(
                $"CREATE DATABASE {QuoteIdentifier(DatabaseName)}",
                cancellationToken);
            _databaseCreated = true;

            await using var context = CreateContext();
            await context.Database.MigrateAsync(cancellationToken);
        }
        catch
        {
            if (_databaseCreated)
            {
                await DropDatabaseAsync(CancellationToken.None);
            }

            throw;
        }
    }

    public TradingBotDbContext CreateContext()
    {
        if (!_databaseCreated)
        {
            throw new InvalidOperationException("Initialize the isolated database before creating a context.");
        }

        var options = new DbContextOptionsBuilder<TradingBotDbContext>()
            .UseNpgsql(DatabaseConnectionString)
            .Options;
        return new TradingBotDbContext(options);
    }

    public async Task<bool> DatabaseExistsAsync(
        string databaseName,
        CancellationToken cancellationToken)
    {
        PostgresTestDatabaseGuard.ValidateDatabaseName(databaseName);
        await using var connection = new NpgsqlConnection(_adminConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT EXISTS (SELECT 1 FROM pg_database WHERE datname = @database_name)",
            connection);
        command.Parameters.AddWithValue("database_name", databaseName);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken) ?? false);
    }

    public async ValueTask DisposeAsync()
    {
        if (_databaseCreated)
        {
            await DropDatabaseAsync(CancellationToken.None);
        }

        GC.SuppressFinalize(this);
    }

    private async Task DropDatabaseAsync(CancellationToken cancellationToken)
    {
        PostgresTestDatabaseGuard.ValidateDatabaseName(DatabaseName);
        NpgsqlConnection.ClearAllPools();
        await ExecuteAdminCommandAsync(
            $"DROP DATABASE IF EXISTS {QuoteIdentifier(DatabaseName)} WITH (FORCE)",
            cancellationToken);
        _databaseCreated = false;
    }

    private async Task ExecuteAdminCommandAsync(string sql, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(_adminConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string QuoteIdentifier(string identifier) =>
        '"' + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + '"';
}
