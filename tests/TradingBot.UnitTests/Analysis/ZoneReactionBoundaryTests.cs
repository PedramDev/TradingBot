using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.UnitTests.Analysis;

public sealed class ZoneReactionBoundaryTests
{
    [Fact]
    public void Analyze_SupplyTouchUsesUpperShadowAndStrictFavorableCloseBack()
    {
        var candles = CreateCandles(
            (5m, 10m, 4m, 9m),
            (7m, 10m, 6m, 8m),
            (8m, 9m, 2m, 3m),
            (3m, 9m, 2m, 5m));
        var options = Options(
            minimumRejectionWickRange: 4m / 7m,
            minimumRejectionCloseLocation: 4m / 7m,
            minimumRejectionPenetrationFraction: 2m / 3m);

        var result = ZoneReactionAnalyzer.Analyze(candles, options);

        var reaction = Assert.Single(result.Reactions);
        Assert.Equal(SupplyDemandZoneType.Supply, reaction.Interaction.Zone.Type);
        Assert.Equal(ZoneReactionState.Rejected, reaction.State);
        Assert.Equal(4m / 7m, reaction.DirectionalWickRange.Value);
        Assert.Equal(4m / 7m, reaction.DirectionalCloseLocation.Value);
        Assert.Equal(2m / 3m, reaction.Interaction.PenetrationFraction.Value);
    }

    [Fact]
    public void Analyze_CloseBackEqualityAndInsufficientShadowDoNotReject()
    {
        var equality = DemandFixture((13m, 14m, 7m, 8m));
        var insufficientShadow = DemandFixture((7.5m, 11m, 7.4m, 10m));

        var equalityResult = ZoneReactionAnalyzer.Analyze(
            equality,
            Options(acceptanceConsecutiveCloses: 3));
        var shadowResult = ZoneReactionAnalyzer.Analyze(
            insufficientShadow,
            Options(
                minimumRejectionWickRange: 0.5m,
                minimumRejectionCloseLocation: 0m,
                acceptanceConsecutiveCloses: 3));

        Assert.Equal(ZoneReactionState.Pending, Assert.Single(equalityResult.Reactions).State);
        Assert.Equal(ZoneReactionState.Pending, Assert.Single(shadowResult.Reactions).State);
        Assert.DoesNotContain(equalityResult.Events, value => value.Kind == ZoneReactionEventKind.Rejected);
        Assert.DoesNotContain(shadowResult.Events, value => value.Kind == ZoneReactionEventKind.Rejected);
    }

    [Fact]
    public void Analyze_ZeroWidthPenetrationCannotRejectEvenAtZeroThreshold()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (6m, 10m, 6m, 6m),
            (6m, 14m, 6m, 13m),
            (13m, 14m, 6m, 10m));

        var result = ZoneReactionAnalyzer.Analyze(candles, Options(
            minimumRejectionWickRange: 0.5m,
            minimumRejectionCloseLocation: 0.5m,
            minimumRejectionPenetrationFraction: 0m));

        var reaction = Assert.Single(result.Reactions);
        Assert.Equal(ZoneMetricStatus.ZeroDenominator, reaction.Interaction.PenetrationFraction.Status);
        Assert.Equal(ZoneReactionState.Pending, reaction.State);
    }

    [Fact]
    public void Analyze_ZeroRangeTouchRetainsTypedMetricsAndCannotReject()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (6m, 10m, 6m, 6m),
            (6m, 14m, 6m, 13m),
            (6m, 6m, 6m, 6m));

        var reaction = Assert.Single(ZoneReactionAnalyzer.Analyze(
            candles,
            Options(
                minimumRejectionWickRange: 0m,
                minimumRejectionCloseLocation: 0m,
                minimumRejectionPenetrationFraction: 0m)).Reactions);

        Assert.Equal(FeatureValueStatus.ZeroDenominator, reaction.DirectionalWickRange.Status);
        Assert.Equal(FeatureValueStatus.ZeroDenominator, reaction.DirectionalCloseLocation.Status);
        Assert.Equal(ZoneMetricStatus.ZeroDenominator, reaction.Interaction.PenetrationFraction.Status);
        Assert.NotEqual(ZoneReactionState.Rejected, reaction.State);
    }

    [Fact]
    public void Analyze_ConfiguredSingleInsideCloseAcceptsAtTouchBoundary()
    {
        var candles = DemandFixture((13m, 14m, 7m, 8m));

        var result = ZoneReactionAnalyzer.Analyze(
            candles,
            Options(acceptanceConsecutiveCloses: 1));

        var reaction = Assert.Single(result.Reactions);
        Assert.Equal(ZoneReactionState.Accepted, reaction.State);
        Assert.Equal(1, reaction.InsideCloseStreak);
        Assert.Equal(candles[3].CloseTimeUtc, reaction.TerminalAtUtc);
    }

    [Fact]
    public void Analyze_InvalidationPrecedesAcceptanceAndTerminatesInteraction()
    {
        var candles = DemandFixture(
            (13m, 14m, 7m, 7m),
            (7m, 8m, 5m, 5m));

        var result = ZoneReactionAnalyzer.Analyze(
            candles,
            Options(acceptanceConsecutiveCloses: 2));

        var reaction = Assert.Single(result.Reactions);
        Assert.Equal(ZoneReactionState.Invalidated, reaction.State);
        Assert.Equal(candles[4].CloseTimeUtc, reaction.TerminalAtUtc);
        Assert.Equal(ZoneReactionEventKind.Invalidated, result.Events[^1].Kind);
        Assert.DoesNotContain(result.Events, value => value.Kind == ZoneReactionEventKind.Accepted);
    }

    [Fact]
    public void Analyze_NextP4TouchMakesPriorPendingInteractionInconclusiveWithoutSharingCandle()
    {
        var candles = DemandFixture(
            (13m, 14m, 7m, 7m),
            (7m, 10m, 7m, 9m),
            (9m, 10m, 7m, 7m));

        var result = ZoneReactionAnalyzer.Analyze(
            candles,
            Options(acceptanceConsecutiveCloses: 3));

        Assert.Collection(
            result.Reactions,
            first =>
            {
                Assert.Equal(ZoneReactionState.Inconclusive, first.State);
                Assert.Equal(candles[5].CloseTimeUtc, first.TerminalAtUtc);
                Assert.Equal(0, first.InsideCloseStreak);
            },
            second =>
            {
                Assert.Equal(ZoneReactionState.Pending, second.State);
                Assert.Equal(1, second.InsideCloseStreak);
            });
    }

    [Fact]
    public void Analyze_GapThroughDoesNotCreateInteraction()
    {
        var candles = DemandFixture((5m, 10m, 4m, 9m));

        var result = ZoneReactionAnalyzer.Analyze(candles, Options());

        Assert.Contains(result.Freshness.Events, value => value.Kind == ZoneFreshnessEventKind.GapThrough);
        Assert.Empty(result.Reactions);
        Assert.Empty(result.Events);
    }

    [Fact]
    public void Analyze_IncompleteAcceptanceStreakRemainsPendingWithoutBackdating()
    {
        var candles = DemandFixture((13m, 14m, 7m, 8m));

        var result = ZoneReactionAnalyzer.Analyze(
            candles,
            Options(acceptanceConsecutiveCloses: 2));

        var reaction = Assert.Single(result.Reactions);
        Assert.Equal(ZoneReactionState.Pending, reaction.State);
        Assert.Equal(1, reaction.InsideCloseStreak);
        Assert.Null(reaction.TerminalAtUtc);
        Assert.Single(result.Events);
        Assert.Equal(ZoneReactionEventKind.Created, result.Events[0].Kind);
    }

    [Fact]
    public void Analyze_AppendingFutureCandlesPreservesPriorEventsForAcceptanceAndInvalidation()
    {
        var accepted = DemandFixture(
            (13m, 14m, 7m, 8m),
            (8m, 9m, 7m, 7.5m));
        var invalidated = DemandFixture(
            (13m, 14m, 7m, 7m),
            (7m, 8m, 5m, 5m));
        var options = Options();

        AssertPrefixEvents(accepted[..4], accepted, options);
        AssertPrefixEvents(invalidated[..4], invalidated, options);
    }

    [Fact]
    public void Analyze_AppendingNextTouchPreservesPriorEventsBeforeBoundary()
    {
        var candles = DemandFixture(
            (13m, 14m, 7m, 7m),
            (7m, 10m, 7m, 9m),
            (9m, 10m, 7m, 7m));
        var options = Options(acceptanceConsecutiveCloses: 3);

        AssertPrefixEvents(candles[..5], candles, options);
    }

    [Fact]
    public void Analyze_InvalidInputsAndOptionsAreRejectedExplicitly()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ZoneReactionOptions(
            minimumRejectionWickRange: -0.1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ZoneReactionOptions(
            minimumRejectionWickRange: 1.1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ZoneReactionOptions(
            minimumRejectionCloseLocation: -0.1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ZoneReactionOptions(
            minimumRejectionPenetrationFraction: 1.1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ZoneReactionOptions(
            acceptanceConsecutiveCloses: 0));

        var candles = DemandFixture((13m, 14m, 7m, 8m));
        var otherProvider = CreateCandle(
            1,
            7m,
            10m,
            6m,
            8m,
            new DataProviderId("OTHER"));
        Assert.Throws<ArgumentNullException>(() => ZoneReactionAnalyzer.Analyze(null!));
        Assert.Throws<ArgumentException>(() => ZoneReactionAnalyzer.Analyze([candles[0], candles[2]]));
        Assert.Throws<ArgumentException>(() => ZoneReactionAnalyzer.Analyze([candles[1], candles[0]]));
        Assert.Throws<ArgumentException>(() => ZoneReactionAnalyzer.Analyze([candles[0], candles[0]]));
        Assert.Throws<ArgumentException>(() => ZoneReactionAnalyzer.Analyze([candles[0], otherProvider]));
    }

    [Fact]
    public void Analyze_EmptyAndPopulatedResultsRetainVersionsOptionsAndReadOnlyCollections()
    {
        var options = Options(minimumRejectionWickRange: 1m / 3m);
        var empty = ZoneReactionAnalyzer.Analyze([], options);
        var populated = ZoneReactionAnalyzer.Analyze(
            DemandFixture((13m, 14m, 7m, 10m)),
            options);

        Assert.Same(options, empty.Options);
        Assert.Equal(ZoneReactionResult.CurrentDefinitionVersion, empty.DefinitionVersion);
        Assert.Equal(CandleFeatureSeries.CurrentDefinitionVersion, empty.CandleFeatureDefinitionVersion);
        Assert.Equal(SupplyDemandResult.CurrentDefinitionVersion, empty.SupplyDemandDefinitionVersion);
        Assert.Equal(ZoneFreshnessResult.CurrentDefinitionVersion, empty.ZoneFreshnessDefinitionVersion);
        Assert.Empty(empty.Reactions);
        Assert.Empty(empty.Events);
        Assert.True(((ICollection<ZoneReactionSnapshot>)empty.Reactions).IsReadOnly);
        Assert.True(((ICollection<ZoneReactionEvent>)empty.Events).IsReadOnly);
        Assert.Throws<NotSupportedException>(() =>
            ((ICollection<ZoneReactionSnapshot>)populated.Reactions).Add(populated.Reactions[0]));
        Assert.Throws<NotSupportedException>(() =>
            ((ICollection<ZoneReactionEvent>)populated.Events).Add(populated.Events[0]));
    }

    [Fact]
    public void Analyze_IsRepeatableAndEventsAreDeterministicallyOrdered()
    {
        var candles = DemandFixture(
            (13m, 14m, 7m, 7m),
            (7m, 10m, 7m, 9m),
            (9m, 10m, 7m, 7m));
        var options = Options(acceptanceConsecutiveCloses: 3);

        var first = ZoneReactionAnalyzer.Analyze(candles, options);
        var second = ZoneReactionAnalyzer.Analyze(candles, options);
        Assert.Equal(first.Events.Select(EventProjection), second.Events.Select(EventProjection));
        Assert.Equal(first.Reactions.Select(ReactionProjection), second.Reactions.Select(ReactionProjection));
        var ordered = first.Events
            .OrderBy(value => value.AvailableAtUtc)
            .ThenBy(value => value.Interaction.Zone.ZoneId)
            .ThenBy(value => value.Interaction.TouchOrdinal)
            .ThenBy(value => value.Kind)
            .Select(EventProjection);
        Assert.Equal(ordered, first.Events.Select(EventProjection));
    }

    [Fact]
    public void Analyze_DecimalExtremePriceOffsetDoesNotOverflow()
    {
        var offset = decimal.MaxValue - 20m;
        var candles = CreateCandles(
            (offset + 9m, offset + 10m, offset + 4m, offset + 5m),
            (offset + 7m, offset + 10m, offset + 6m, offset + 8m),
            (offset + 8m, offset + 14m, offset + 7m, offset + 13m),
            (offset + 13m, offset + 14m, offset + 7m, offset + 10m));

        var exception = Record.Exception(() => ZoneReactionAnalyzer.Analyze(
            candles,
            Options(
                minimumRejectionWickRange: 3m / 7m,
                minimumRejectionCloseLocation: 3m / 7m,
                minimumRejectionPenetrationFraction: 0.5m)));

        Assert.Null(exception);
    }

    private static void AssertPrefixEvents(
        Candle[] prefixCandles,
        Candle[] fullCandles,
        ZoneReactionOptions options)
    {
        var prefix = ZoneReactionAnalyzer.Analyze(prefixCandles, options);
        var full = ZoneReactionAnalyzer.Analyze(fullCandles, options);
        var cutoff = prefixCandles[^1].CloseTimeUtc;

        Assert.Equal(
            prefix.Events.Select(EventProjection),
            full.Events.Where(value => value.AvailableAtUtc <= cutoff).Select(EventProjection));
    }

    private static object EventProjection(ZoneReactionEvent value) => new
    {
        value.Interaction.Zone.ZoneId,
        value.Interaction.TouchOrdinal,
        value.Kind,
        value.State,
        value.AvailableAtUtc,
        value.InsideCloseStreak,
    };

    private static object ReactionProjection(ZoneReactionSnapshot value) => new
    {
        value.Interaction.InteractionId,
        value.Interaction.Zone.ZoneId,
        value.Interaction.TouchOrdinal,
        value.State,
        value.InsideCloseStreak,
        value.TerminalAtUtc,
        WickStatus = value.DirectionalWickRange.Status,
        WickValue = value.DirectionalWickRange.Value,
        CloseStatus = value.DirectionalCloseLocation.Status,
        CloseValue = value.DirectionalCloseLocation.Value,
    };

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

    private static Candle[] DemandFixture(
        params (decimal Open, decimal High, decimal Low, decimal Close)[] later) =>
        CreateCandles([
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            .. later,
        ]);

    private static readonly DateTimeOffset Start =
        new(2026, 8, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Instrument Instrument =
        new("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");

    private static Candle[] CreateCandles(
        params (decimal Open, decimal High, decimal Low, decimal Close)[] values) =>
        values.Select((value, index) => CreateCandle(
            index,
            value.Open,
            value.High,
            value.Low,
            value.Close,
            new DataProviderId("BINANCE"))).ToArray();

    private static Candle CreateCandle(
        int index,
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        DataProviderId provider)
    {
        var openTime = Start.AddMinutes(index * 15);
        return new Candle(
            Instrument,
            Timeframe.M15,
            openTime,
            openTime.AddMinutes(15),
            open,
            high,
            low,
            close,
            1m,
            provider,
            "V1");
    }
}
