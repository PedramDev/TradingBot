using Microsoft.Extensions.Configuration;

namespace TradingBot.IntegrationTests.Persistence;

internal static class PostgresTestConfiguration
{
    public static string LoadAdminConnectionString()
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .AddEnvironmentVariables()
            .Build();

        return configuration.GetConnectionString("TestAdmin")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:TestAdmin must be configured for integration tests.");
    }
}
