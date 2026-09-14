using System.Text.Json;
using TradingBot.CoreE2E;


namespace TradingBot.UnitTests.CoreE2E;

public sealed class CoreE2EOutputTests
{
    [Fact]
    public void Create_WhenVerificationPasses_EmitsPassAndExplicitManifest()
    {
        var manifest = CoreE2EManifest.Approved;
        var candles = CoreE2ETestCandles.Create(manifest, 480);
        var verification = new CoreE2EVerifier().VerifyPrefixSource(candles, manifest);

        var output = CoreE2EOutput.Create(verification, manifest);
        var json = JsonSerializer.Serialize(output);

        Assert.Equal("CORE_E2E_PASS", output.Verdict);
        Assert.Contains("\"DatasetDefinitionId\":\"de0166dd-a807-5ac6-bb96-836c156ced3e\"", json, StringComparison.Ordinal);
        Assert.Contains(manifest.ManifestSha256, json, StringComparison.Ordinal);
        Assert.Equal(14, output.Stages.Count);
    }

    [Fact]
    public void Create_WhenReplayFails_EmitsFail()
    {
        var manifest = CoreE2EManifest.Approved;
        var candles = CoreE2ETestCandles.Create(manifest, 480);
        var valid = new CoreE2EVerifier().VerifyPrefixSource(candles, manifest);
        var invalid = valid with { ReplayPassed = false };

        var output = CoreE2EOutput.Create(invalid, manifest);

        Assert.Equal("CORE_E2E_FAIL", output.Verdict);
    }
}

internal static class CoreE2ETestCandles
{
    public static IReadOnlyList<global::TradingBot.Domain.Candle> Create(CoreE2EManifest manifest, int count)
    {
        var result = new global::TradingBot.Domain.Candle[count];
        for (var index = 0; index < count; index++)
        {
            var openTime = manifest.Dataset.FromUtc.AddMinutes(index * 15);
            var wave = index % 20;
            var open = 100m + wave;
            var close = open + (wave % 2 == 0 ? 2m : -1m);
            result[index] = new global::TradingBot.Domain.Candle(
                manifest.Instrument,
                global::TradingBot.Domain.Timeframe.M15,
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
