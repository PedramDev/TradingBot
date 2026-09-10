using TradingBot.Infrastructure.Persistence;

namespace TradingBot.IntegrationTests.Persistence;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PostgresCollection : ICollectionFixture<PostgresDatabaseFixture>
{
    public const string Name = "Native PostgreSQL integration tests";
}

public sealed class PostgresDatabaseFixture : IAsyncLifetime
{
    private PostgresDatabaseHarness? _harness;

    public string AdminConnectionString { get; private set; } = string.Empty;

    public string DatabaseConnectionString =>
        _harness?.DatabaseConnectionString ??
        throw new InvalidOperationException("The PostgreSQL fixture has not been initialized.");

    public async Task InitializeAsync()
    {
        AdminConnectionString = PostgresTestConfiguration.LoadAdminConnectionString();

        _harness = new PostgresDatabaseHarness(AdminConnectionString);
        await _harness.InitializeAsync(CancellationToken.None);
    }

    public TradingBotDbContext CreateContext() =>
        _harness?.CreateContext() ??
        throw new InvalidOperationException("The PostgreSQL fixture has not been initialized.");

    public async Task DisposeAsync()
    {
        if (_harness is not null)
        {
            await _harness.DisposeAsync();
        }
    }
}
