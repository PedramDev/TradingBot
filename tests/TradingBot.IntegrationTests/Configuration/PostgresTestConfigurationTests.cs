using Npgsql;
using TradingBot.IntegrationTests.Persistence;

namespace TradingBot.IntegrationTests.Configuration;

public sealed class PostgresTestConfigurationTests
{
    [Fact]
    public void LoadAdminConnectionString_UsesIntegrationAppSettingsByDefault()
    {
        const string key = "ConnectionStrings__TestAdmin";
        var original = Environment.GetEnvironmentVariable(key);

        try
        {
            Environment.SetEnvironmentVariable(key, null);

            var connection = new NpgsqlConnectionStringBuilder(
                PostgresTestConfiguration.LoadAdminConnectionString());

            Assert.Equal("localhost", connection.Host);
            Assert.Equal(5432, connection.Port);
            Assert.Equal("postgres", connection.Database);
            Assert.Equal("postgres", connection.Username);
            Assert.False(connection.Pooling);
            Assert.True(string.IsNullOrEmpty(connection.Password));
        }
        finally
        {
            Environment.SetEnvironmentVariable(key, original);
        }
    }

    [Fact]
    public void LoadAdminConnectionString_EnvironmentVariableOverridesJson()
    {
        const string key = "ConnectionStrings__TestAdmin";
        const string overrideValue =
            "Host=127.0.0.1;Port=5432;Database=postgres;Username=postgres;Pooling=false;Application Name=OVERRIDE";
        var original = Environment.GetEnvironmentVariable(key);

        try
        {
            Environment.SetEnvironmentVariable(key, overrideValue);

            var connection = new NpgsqlConnectionStringBuilder(
                PostgresTestConfiguration.LoadAdminConnectionString());

            Assert.Equal("127.0.0.1", connection.Host);
            Assert.Equal("OVERRIDE", connection.ApplicationName);
        }
        finally
        {
            Environment.SetEnvironmentVariable(key, original);
        }
    }
}
