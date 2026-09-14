using TradingBot.CoreE2E;

namespace TradingBot.UnitTests.CoreE2E;

public sealed class CoreE2EApplicationTests
{
    [Fact]
    public async Task ExecuteAsync_WhenConnectionIsMissing_ReturnsBlockedWithoutReading()
    {
        var reader = new StubReader();
        var output = new StringWriter();

        var exitCode = await new CoreE2EApplication(reader).ExecuteAsync(null, output);

        Assert.Equal(2, exitCode);
        Assert.Contains("CORE_E2E_BLOCKED", output.ToString(), StringComparison.Ordinal);
        Assert.False(reader.WasCalled);
    }

    private sealed class StubReader : IResearchDatasetReader
    {
        public bool WasCalled { get; private set; }

        public Task<ApprovedResearchDataset> ReadAsync(
            string connectionString,
            CoreE2EManifest manifest,
            CancellationToken cancellationToken = default)
        {
            WasCalled = true;
            throw new NotSupportedException();
        }
    }
}
