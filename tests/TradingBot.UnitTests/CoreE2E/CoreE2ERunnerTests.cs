using TradingBot.CoreE2E;
using TradingBot.Domain;
using TradingBot.MarketData;

namespace TradingBot.UnitTests.CoreE2E;

public sealed class CoreE2ERunnerTests
{
    [Fact]
    public void Run_WhenApprovedCoverageIsIncomplete_FailsClosed()
    {
        var manifest = CoreE2EManifest.Approved;
        var candles = CreateCandles(manifest, 960);

        Assert.Throws<InvalidDataException>(() => new CoreE2ERunner().Run(candles, manifest));
    }

    [Fact]
    public void Run_ProducesAllStagesAndDeterministicSummary()
    {
        var manifest = CoreE2EManifest.Approved;
        var candles = CreateCandles(manifest, 960);
        var runner = new CoreE2ERunner();

        var first = runner.RunPrefixForVerification(candles, manifest);
        var replay = runner.RunPrefixForVerification(candles, CoreE2EManifest.CreateApproved());

        Assert.Equal(Enum.GetValues<CoreE2EStage>(), first.Stages.Select(value => value.Stage));
        Assert.All(first.Stages, stage => Assert.False(string.IsNullOrWhiteSpace(stage.DefinitionVersion)));
        Assert.Equal(candles.Count, first.TimeframeCandleCounts["M15"]);
        Assert.Equal(CandleResampler.Resample(candles, Timeframe.H1).Count, first.TimeframeCandleCounts["H1"]);
        Assert.Equal(CandleResampler.Resample(candles, Timeframe.H4).Count, first.TimeframeCandleCounts["H4"]);
        Assert.Same(first.Artifacts.SupplyDemand, first.Artifacts.Freshness.SupplyDemand);
        Assert.Equal(first.CanonicalSummaryJson, replay.CanonicalSummaryJson);
        Assert.Equal(first.SummarySha256, replay.SummarySha256);
        Assert.Matches("^[0-9a-f]{64}$", first.SummarySha256);
    }

    [Fact]
    public void Run_WhenSourceIdentityDiffers_FailsClosed()
    {
        var manifest = CoreE2EManifest.Approved;
        var candles = CreateCandles(manifest, 32).ToArray();
        var first = candles[0];
        candles[0] = new Candle(
            first.Instrument,
            first.Timeframe,
            first.OpenTimeUtc,
            first.CloseTimeUtc,
            first.Open,
            first.High,
            first.Low,
            first.Close,
            first.Volume,
            first.Provider,
            "OTHER");

        Assert.Throws<InvalidDataException>(() =>
            new CoreE2ERunner().RunPrefixForVerification(candles, manifest));
    }

    private static IReadOnlyList<Candle> CreateCandles(CoreE2EManifest manifest, int count)
    {
        var candles = new Candle[count];
        for (var index = 0; index < count; index++)
        {
            var openTime = manifest.Dataset.FromUtc.AddMinutes(15 * index);
            var block = index % 12;
            var baseline = 100m + (index / 12) % 7;
            var open = baseline + block switch
            {
                0 => 3m,
                1 => 2m,
                2 => 2.1m,
                3 => 2m,
                4 => 4m,
                5 => 5m,
                6 => 4m,
                7 => 3m,
                8 => 2m,
                9 => 1m,
                10 => 2m,
                _ => 3m,
            };
            var close = open + (block % 3 - 1) * 0.8m;
            var high = Math.Max(open, close) + 0.7m;
            var low = Math.Min(open, close) - 0.7m;
            candles[index] = new Candle(
                manifest.Instrument,
                Timeframe.M15,
                openTime,
                openTime.AddMinutes(15),
                open,
                high,
                low,
                close,
                100m + index,
                manifest.Provider,
                manifest.SourceVersion);
        }

        return Array.AsReadOnly(candles);
    }
}
