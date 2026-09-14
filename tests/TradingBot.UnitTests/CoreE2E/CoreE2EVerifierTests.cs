using TradingBot.CoreE2E;
using TradingBot.Domain;

namespace TradingBot.UnitTests.CoreE2E;

public sealed class CoreE2EVerifierTests
{
    [Fact]
    public void Verify_ReplayAndDeterministicPrefixesAreInvariant()
    {
        var manifest = CoreE2EManifest.Approved;
        var candles = CreateCandles(manifest, 960);

        var result = new CoreE2EVerifier().VerifyPrefixSource(candles, manifest);

        Assert.True(result.ReplayPassed);
        Assert.True(result.PrefixInvariancePassed);
        Assert.True(result.PrefixChecks.Count >= 3);
        Assert.All(result.PrefixChecks, value =>
        {
            Assert.True(value.Passed);
            Assert.Equal(value.FullProjectionSha256, value.PrefixProjectionSha256);
        });
    }

    private static IReadOnlyList<Candle> CreateCandles(CoreE2EManifest manifest, int count)
    {
        var result = new Candle[count];
        for (var index = 0; index < count; index++)
        {
            var openTime = manifest.Dataset.FromUtc.AddMinutes(index * 15);
            var wave = index % 20;
            var open = 100m + wave;
            var close = open + (wave % 2 == 0 ? 2m : -1m);
            result[index] = new Candle(
                manifest.Instrument,
                Timeframe.M15,
                openTime,
                openTime.AddMinutes(15),
                open,
                Math.Max(open, close) + 1m,
                Math.Min(open, close) - 1m,
                close,
                1000m + index,
                manifest.Provider,
                manifest.SourceVersion);
        }

        return Array.AsReadOnly(result);
    }
}
