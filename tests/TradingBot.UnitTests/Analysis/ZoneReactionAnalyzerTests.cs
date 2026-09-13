using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.UnitTests.Analysis;

public sealed class ZoneReactionAnalyzerTests
{
    [Fact]
    public void Analyze_DemandTouchWithQualifiedShadowAndStrictCloseBackRejectsAtTouchClose()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 7m, 10m));
        var options = Options(
            minimumRejectionWickRange: 3m / 7m,
            minimumRejectionCloseLocation: 3m / 7m,
            minimumRejectionPenetrationFraction: 0.5m);

        var result = ZoneReactionAnalyzer.Analyze(candles, options);

        var reaction = Assert.Single(result.Reactions);
        Assert.Equal(ZoneReactionState.Rejected, reaction.State);
        Assert.Equal(candles[3].CloseTimeUtc, reaction.TerminalAtUtc);
        Assert.Equal(3m / 7m, reaction.DirectionalWickRange.Value);
        Assert.Equal(3m / 7m, reaction.DirectionalCloseLocation.Value);
        Assert.Equal(0.5m, reaction.Interaction.PenetrationFraction.Value);
        Assert.True(reaction.Interaction.IsFtb);
        Assert.Equal(ZoneReactionEventKind.Rejected, result.Events[^1].Kind);
    }

    [Fact]
    public void Analyze_TwoConsecutiveInclusiveInsideClosesAcceptAtSecondClose()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 7m, 8m),
            (8m, 9m, 7m, 7.5m));

        var result = ZoneReactionAnalyzer.Analyze(candles, Options());

        var reaction = Assert.Single(result.Reactions);
        Assert.Equal(ZoneReactionState.Accepted, reaction.State);
        Assert.Equal(2, reaction.InsideCloseStreak);
        Assert.Equal(candles[4].CloseTimeUtc, reaction.TerminalAtUtc);
        Assert.Equal(ZoneReactionEventKind.Accepted, result.Events[^1].Kind);
    }

    [Fact]
    public void Analyze_ExplicitFreshnessRetainsExactP4AndFreezesTouchTimeObservation()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 7m, 8m),
            (8m, 9m, 7m, 7.5m));
        var options = Options();
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, options.SupplyDemandOptions);

        var result = ZoneReactionAnalyzer.Analyze(candles, freshness, options);

        Assert.Same(freshness, result.Freshness);
        var observation = Assert.Single(result.TouchObservations);
        Assert.Same(options, observation.Options);
        Assert.Same(
            freshness.Events.Single(value => value.Kind == ZoneFreshnessEventKind.FirstTouch),
            observation.Interaction.Touch);
        Assert.Equal(candles[3].CloseTimeUtc, observation.AvailableAtUtc);
        Assert.Equal(ZoneReactionState.Pending, observation.Classification);
        Assert.Equal(1, observation.InsideCloseStreak);
        Assert.InRange(observation.InsideCloseStreak, 0, 1);
        Assert.Equal(ZoneReactionState.Accepted, Assert.Single(result.Reactions).State);
        Assert.Equal(1, observation.InsideCloseStreak);
        Assert.Null(observation.TerminalAtUtc);
    }

    [Fact]
    public void Analyze_ExplicitFreshnessRejectsSourceOrOptionMismatch()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m));
        var options = Options();
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, options.SupplyDemandOptions);

        Assert.Throws<ArgumentException>(() => ZoneReactionAnalyzer.Analyze(
            candles[..^1],
            freshness,
            options));
        Assert.Throws<ArgumentException>(() => ZoneReactionAnalyzer.Analyze(
            candles,
            freshness,
            new ZoneReactionOptions(
                new SupplyDemandOptions(new CandleFeatureOptions(2, 1)))));
    }

    [Fact]
    public void Analyze_LaterInvalidationDoesNotMutateTouchTimeObservation()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 7m, 8m),
            (8m, 9m, 4m, 5m));
        var options = Options();
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, options.SupplyDemandOptions);

        var result = ZoneReactionAnalyzer.Analyze(candles, freshness, options);

        var observation = Assert.Single(result.TouchObservations);
        Assert.Equal(ZoneReactionState.Pending, observation.Classification);
        Assert.Equal(1, observation.InsideCloseStreak);
        Assert.Equal(ZoneReactionState.Invalidated, Assert.Single(result.Reactions).State);
        Assert.Null(observation.TerminalAtUtc);
    }

    private static ZoneReactionOptions Options(
        decimal minimumRejectionWickRange = 0.5m,
        decimal minimumRejectionCloseLocation = 0.75m,
        decimal minimumRejectionPenetrationFraction = 0m,
        int acceptanceConsecutiveCloses = 2) => new(
            supplyDemandOptions: new SupplyDemandOptions(
                featureOptions: new CandleFeatureOptions(1, 1)),
            minimumRejectionWickRange: minimumRejectionWickRange,
            minimumRejectionCloseLocation: minimumRejectionCloseLocation,
            minimumRejectionPenetrationFraction: minimumRejectionPenetrationFraction,
            acceptanceConsecutiveCloses: acceptanceConsecutiveCloses);

    private static readonly DateTimeOffset Start =
        new(2026, 7, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Instrument Instrument =
        new("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");

    private static Candle[] CreateCandles(
        params (decimal Open, decimal High, decimal Low, decimal Close)[] values) =>
        values.Select((value, index) =>
        {
            var openTime = Start.AddMinutes(index * 15);
            return new Candle(
                Instrument,
                Timeframe.M15,
                openTime,
                openTime.AddMinutes(15),
                value.Open,
                value.High,
                value.Low,
                value.Close,
                1m,
                new DataProviderId("BINANCE"),
                "V1");
        }).ToArray();
}
