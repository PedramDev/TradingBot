using System.Collections;
using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.UnitTests.Analysis;

public sealed class SupplyDemandZoneAnalyzerTests
{
    [Theory]
    [InlineData(true, true, SupplyDemandPattern.Rbr, SupplyDemandZoneType.Demand)]
    [InlineData(false, true, SupplyDemandPattern.Dbr, SupplyDemandZoneType.Demand)]
    [InlineData(false, false, SupplyDemandPattern.Dbd, SupplyDemandZoneType.Supply)]
    [InlineData(true, false, SupplyDemandPattern.Rbd, SupplyDemandZoneType.Supply)]
    public void Analyze_DetectsApprovedPatternFamilies(
        bool arrivalRally,
        bool departureRally,
        SupplyDemandPattern pattern,
        SupplyDemandZoneType type)
    {
        var candles = CreatePattern(arrivalRally, departureRally);

        var zone = Assert.Single(SupplyDemandZoneAnalyzer.Analyze(candles, Options()).Zones);

        Assert.Equal(pattern, zone.Pattern);
        Assert.Equal(type, zone.Type);
        Assert.Equal(candles[2].CloseTimeUtc, zone.ConfirmedAtUtc);
        Assert.Equal(zone.ConfirmedAtUtc, zone.AvailableAtUtc);
        Assert.Equal(candles[1].CloseTimeUtc, zone.CreatedAtUtc);
        Assert.Equal(1, zone.ZoneId);
    }

    [Fact]
    public void Analyze_DoesNotExposeZoneBeforeDepartureCloses()
    {
        var candles = CreatePattern(arrivalRally: false, departureRally: true);

        Assert.Empty(SupplyDemandZoneAnalyzer.Analyze(candles[..2], Options()).Zones);
        Assert.Single(SupplyDemandZoneAnalyzer.Analyze(candles, Options()).Zones);
    }

    [Fact]
    public void Analyze_MultipleBaseCandlesComputesDemandBoundsAndSeparateDepartureMetrics()
    {
        var candles = CreateCandles(
            (5m, 10m, 4m, 9m),
            (9m, 10m, 8m, 9m),
            (9m, 11m, 7m, 10m),
            (10m, 14m, 9m, 13m));

        var zone = Assert.Single(SupplyDemandZoneAnalyzer.Analyze(candles, Options()).Zones);

        Assert.Equal(7m, zone.Distal);
        Assert.Equal(10m, zone.Proximal);
        Assert.Equal(7m, zone.LowerBound);
        Assert.Equal(10m, zone.UpperBound);
        Assert.Equal(2, zone.BaseCandles.Count);
        Assert.Equal(3m / 5m, zone.DepartureQuality.BodyAtr);
        Assert.Equal(5m / 5m, zone.DepartureQuality.RangeAtr);
        Assert.Equal(2m / 5m, zone.DepartureQuality.CloseBeyondBaseAtr);
        Assert.Equal(3m / 5m, zone.ZoneWidthAtr);
    }

    [Fact]
    public void Analyze_SupplyBoundsUseBodyBottomAndBaseHigh()
    {
        var zone = Assert.Single(SupplyDemandZoneAnalyzer.Analyze(
            CreatePattern(arrivalRally: true, departureRally: false),
            Options()).Zones);

        Assert.Equal(7m, zone.Proximal);
        Assert.Equal(10m, zone.Distal);
        Assert.Equal(7m, zone.LowerBound);
        Assert.Equal(10m, zone.UpperBound);
    }

    [Fact]
    public void Analyze_ExactBaseAndLegThresholdsAreInclusive()
    {
        var candles = CreateCandles(
            (4m, 10m, 4m, 10m),
            (8m, 10m, 6m, 10m),
            (10m, 14m, 10m, 14m));
        var options = new SupplyDemandOptions(
            featureOptions: new CandleFeatureOptions(1, 1),
            baseMaxRangeAtr: 1m,
            baseMaxBodyRange: 0.5m,
            legMinBodyAtr: 1m);

        Assert.Single(SupplyDemandZoneAnalyzer.Analyze(candles, options).Zones);
    }

    [Fact]
    public void Analyze_WhenCandleMeetsBaseAndLegThresholds_BasePrecedenceExtendsMaximalRun()
    {
        var candles = CreateCandles(
            (0m, 1m, 0m, 0.5m),
            (0.5m, 1.5m, 0.5m, 1m),
            (1m, 3m, 1m, 2m));

        var result = SupplyDemandZoneAnalyzer.Analyze(candles, Options());

        Assert.Empty(result.Zones);
    }

    [Fact]
    public void Analyze_WhenMaximalBaseRunExceedsLimit_RejectsWholeRun()
    {
        var candles = CreateCandles(
            (5m, 10m, 4m, 9m),
            (9m, 10m, 8m, 9m),
            (9m, 10m, 8m, 9m),
            (9m, 10m, 8m, 9m),
            (9m, 10m, 8m, 9m),
            (9m, 14m, 8m, 13m));

        var result = SupplyDemandZoneAnalyzer.Analyze(candles, Options());

        Assert.Empty(result.Zones);
    }

    [Fact]
    public void Analyze_ThreeBaseCandlesAtMaximumAreAccepted()
    {
        var candles = CreateCandles(
            (5m, 10m, 4m, 9m),
            (9m, 10m, 8m, 9m),
            (9m, 10m, 8m, 9m),
            (9m, 10m, 8m, 9m),
            (9m, 14m, 8m, 13m));

        var zone = Assert.Single(SupplyDemandZoneAnalyzer.Analyze(candles, Options()).Zones);

        Assert.Equal(3, zone.BaseCandles.Count);
    }

    [Fact]
    public void Analyze_DojiLegAndDepartureAtBaseBoundaryDoNotCreateZone()
    {
        var dojiArrival = CreateCandles(
            (7m, 10m, 4m, 7m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m));
        var boundaryDeparture = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 12m, 7m, 10m));

        Assert.Empty(SupplyDemandZoneAnalyzer.Analyze(dojiArrival, Options()).Zones);
        Assert.Empty(SupplyDemandZoneAnalyzer.Analyze(boundaryDeparture, Options()).Zones);
    }

    [Fact]
    public void Analyze_ZeroAtrOrZeroRangeCannotCreateBase()
    {
        var flat = CreateCandles(
            (0m, 0m, 0m, 0m),
            (0m, 0m, 0m, 0m),
            (0m, 0m, 0m, 0m));

        Assert.Empty(SupplyDemandZoneAnalyzer.Analyze(flat, Options()).Zones);
    }

    [Fact]
    public void Analyze_DemandInvalidatesOnlyOnLaterStrictCloseBelowDistal()
    {
        var pattern = CreatePattern(arrivalRally: false, departureRally: true);
        var candles = pattern.Concat(CreateCandlesFromIndex(
            3,
            (10m, 11m, 5m, 6m),
            (6m, 7m, 5m, 5.9m))).ToArray();

        var events = SupplyDemandZoneAnalyzer.Analyze(candles, Options()).LifecycleEvents;

        Assert.Single(
            SupplyDemandZoneAnalyzer.Analyze(candles[..4], Options()).LifecycleEvents);

        Assert.Collection(
            events,
            active => Assert.Equal(ZoneLifecycleState.Active, active.State),
            invalidated =>
            {
                Assert.Equal(ZoneLifecycleState.Invalidated, invalidated.State);
                Assert.Equal(candles[4], invalidated.Trigger);
                Assert.Equal(ZoneInvalidationReason.CloseBeyondDistal, invalidated.InvalidationReason);
            });
    }

    [Fact]
    public void Analyze_SupplyInvalidatesOnlyOnLaterStrictCloseAboveDistal()
    {
        var pattern = CreatePattern(arrivalRally: true, departureRally: false);
        var candles = pattern.Concat(CreateCandlesFromIndex(
            3,
            (3m, 11m, 2m, 10m),
            (10m, 11m, 9m, 10.1m))).ToArray();

        var events = SupplyDemandZoneAnalyzer.Analyze(candles, Options()).LifecycleEvents;

        Assert.Single(
            SupplyDemandZoneAnalyzer.Analyze(candles[..4], Options()).LifecycleEvents);

        Assert.Collection(
            events,
            active => Assert.Equal(ZoneLifecycleState.Active, active.State),
            invalidated =>
            {
                Assert.Equal(ZoneLifecycleState.Invalidated, invalidated.State);
                Assert.Equal(candles[4], invalidated.Trigger);
            });
    }

    [Fact]
    public void Analyze_WhenExistingZoneInvalidatesAsNewZoneConfirms_EmitsInvalidationFirst()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (8m, 11m, 7m, 10m),
            (7m, 9m, 5m, 7m),
            (7m, 8m, 3m, 4m));

        var result = SupplyDemandZoneAnalyzer.Analyze(candles, Options());
        var sameCloseEvents = result.LifecycleEvents
            .Where(value => value.AvailableAtUtc == candles[5].CloseTimeUtc)
            .ToArray();

        Assert.Collection(
            sameCloseEvents,
            invalidated =>
            {
                Assert.Equal(1, invalidated.Zone.ZoneId);
                Assert.Equal(ZoneLifecycleState.Invalidated, invalidated.State);
            },
            active =>
            {
                Assert.Equal(2, active.Zone.ZoneId);
                Assert.Equal(ZoneLifecycleState.Active, active.State);
            });
    }

    [Fact]
    public void Analyze_NewZoneBridgesDisjointZonesIntoTransitiveMergeSnapshot()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 9m, 10m),
            (10m, 12m, 9m, 11m),
            (11m, 15m, 10m, 14m),
            (14m, 15m, 9m, 10m),
            (9m, 11m, 7m, 10m),
            (10m, 14m, 9m, 13m));

        var result = SupplyDemandZoneAnalyzer.Analyze(candles, Options());

        Assert.Equal(3, result.Zones.Count);
        var merge = Assert.Single(result.MergeSnapshots);
        Assert.Equal([1L, 2L, 3L], merge.MemberZoneIds);
        Assert.Equal(6m, merge.LowerBound);
        Assert.Equal(11m, merge.UpperBound);
        Assert.Equal(candles[8].CloseTimeUtc, merge.AvailableAtUtc);
    }

    [Fact]
    public void Analyze_SameTypeZonesTouchingAtBoundaryMergeButOppositeTypesDoNot()
    {
        var touchingDemand = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 8m, 9m),
            (8m, 11m, 8m, 9m),
            (9m, 14m, 9m, 13m));

        var demandResult = SupplyDemandZoneAnalyzer.Analyze(touchingDemand, Options());
        Assert.Single(demandResult.MergeSnapshots);
        Assert.Equal(8m, demandResult.Zones[0].UpperBound);
        Assert.Equal(8m, demandResult.Zones[1].LowerBound);

        var oppositeTypes = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (9m, 14m, 8m, 13m),
            (10m, 12m, 7m, 9m),
            (9m, 10m, 4m, 5m));

        var oppositeResult = SupplyDemandZoneAnalyzer.Analyze(oppositeTypes, Options());
        Assert.Equal(2, oppositeResult.Zones.Count);
        Assert.Empty(oppositeResult.MergeSnapshots);
    }

    [Fact]
    public void Analyze_ProperContainmentCreatesNestedRelationshipButEqualIntervalsDoNot()
    {
        var nestedCandles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 8m, 9m),
            (7m, 9m, 6.5m, 7.5m),
            (7.5m, 12m, 7m, 11m));

        var nested = SupplyDemandZoneAnalyzer.Analyze(nestedCandles, Options());
        var relation = Assert.Single(nested.NestedRelationships);
        Assert.Equal(1, relation.OuterZoneId);
        Assert.Equal(2, relation.InnerZoneId);

        var equalCandles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 7m, 8m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m));

        Assert.Empty(SupplyDemandZoneAnalyzer.Analyze(equalCandles, Options()).NestedRelationships);
    }

    [Fact]
    public void Analyze_FutureAppendDoesNotRewritePriorAvailableOutputs()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 5m, 6m),
            (6m, 7m, 5m, 5.9m));

        var prefix = SupplyDemandZoneAnalyzer.Analyze(candles[..3], Options());
        var complete = SupplyDemandZoneAnalyzer.Analyze(candles, Options());

        Assert.Equal(
            prefix.Zones.Select(ZoneFingerprint),
            complete.Zones.Take(prefix.Zones.Count).Select(ZoneFingerprint));
        Assert.Equal(
            prefix.LifecycleEvents.Select(EventFingerprint),
            complete.LifecycleEvents
                .Where(value => value.AvailableAtUtc <= candles[2].CloseTimeUtc)
                .Select(EventFingerprint));
    }

    [Fact]
    public void Analyze_RecordsVersionsOptionsAndReadOnlyOutputs()
    {
        var options = Options();

        var result = SupplyDemandZoneAnalyzer.Analyze(CreatePattern(false, true), options);

        Assert.Equal("P3.SUPPLY_DEMAND.V1", result.DefinitionVersion);
        Assert.Equal("P1.CANDLE_FEATURES.V1", result.CandleFeatureDefinitionVersion);
        Assert.Same(options, result.Options);
        Assert.True(((ICollection<SupplyDemandZone>)result.Zones).IsReadOnly);
        Assert.True(((ICollection<ZoneLifecycleEvent>)result.LifecycleEvents).IsReadOnly);
        Assert.True(((ICollection<ZoneMergeSnapshot>)result.MergeSnapshots).IsReadOnly);
        Assert.True(((ICollection<NestedZoneRelationship>)result.NestedRelationships).IsReadOnly);
        Assert.True(((ICollection<Candle>)result.Zones[0].BaseCandles).IsReadOnly);
    }

    [Fact]
    public void Analyze_RetainsExactReadOnlyCanonicalSourceSequence()
    {
        var candles = CreatePattern(false, true);

        var result = SupplyDemandZoneAnalyzer.Analyze(candles, Options());

        Assert.Equal(candles, result.SourceCandles);
        Assert.NotSame(candles, result.SourceCandles);
        Assert.True(((ICollection<Candle>)result.SourceCandles).IsReadOnly);
        Assert.Throws<NotSupportedException>(() => ((IList)result.SourceCandles).Clear());
        var retainedFirst = result.SourceCandles[0];
        candles[0] = candles[1];
        Assert.Same(retainedFirst, result.SourceCandles[0]);
    }

    [Fact]
    public void Analyze_ZeroZoneAndEmptyResultsStillRetainCanonicalSourceSequence()
    {
        var zeroZoneCandles = CreatePattern(false, true)[..2];

        var zeroZone = SupplyDemandZoneAnalyzer.Analyze(zeroZoneCandles, Options());
        var empty = SupplyDemandZoneAnalyzer.Analyze([], Options());

        Assert.Empty(zeroZone.Zones);
        Assert.Equal(zeroZoneCandles, zeroZone.SourceCandles);
        Assert.True(((ICollection<Candle>)zeroZone.SourceCandles).IsReadOnly);
        Assert.Empty(empty.Zones);
        Assert.Empty(empty.SourceCandles);
        Assert.True(((ICollection<Candle>)empty.SourceCandles).IsReadOnly);
    }

    [Fact]
    public void Analyze_DefaultAtrWarmupIsExplicitAndRepeatedRunsAreEquivalent()
    {
        var candles = CreatePattern(false, true);

        Assert.Empty(SupplyDemandZoneAnalyzer.Analyze(candles).Zones);

        var first = SupplyDemandZoneAnalyzer.Analyze(candles, Options());
        var second = SupplyDemandZoneAnalyzer.Analyze(candles, Options());
        Assert.Equal(first.Zones.Select(ZoneFingerprint), second.Zones.Select(ZoneFingerprint));
        Assert.Equal(
            first.LifecycleEvents.Select(EventFingerprint),
            second.LifecycleEvents.Select(EventFingerprint));
    }

    [Fact]
    public void Analyze_InvalidSeriesIsRejectedWithoutRepair()
    {
        var candles = CreatePattern(false, true);

        Assert.Throws<ArgumentNullException>(() => SupplyDemandZoneAnalyzer.Analyze(null!));
        Assert.Throws<ArgumentException>(() =>
            SupplyDemandZoneAnalyzer.Analyze([candles[0], candles[2]], Options()));
        Assert.Throws<ArgumentException>(() =>
            SupplyDemandZoneAnalyzer.Analyze([candles[1], candles[0]], Options()));
    }

    [Fact]
    public void SupplyDemandOptions_InvalidValuesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SupplyDemandOptions(maximumBaseCandles: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SupplyDemandOptions(baseMaxRangeAtr: -0.1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SupplyDemandOptions(baseMaxBodyRange: -0.1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SupplyDemandOptions(baseMaxBodyRange: 1.1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SupplyDemandOptions(legMinBodyAtr: -0.1m));
    }

    private static SupplyDemandOptions Options() =>
        new(featureOptions: new CandleFeatureOptions(atrPeriod: 1, atrPercentileLookback: 1));

    private static object ZoneFingerprint(SupplyDemandZone zone) => new
    {
        zone.ZoneId,
        zone.Type,
        zone.Pattern,
        zone.Proximal,
        zone.Distal,
        zone.CreatedAtUtc,
        zone.ConfirmedAtUtc,
        BaseTimes = string.Join(",", zone.BaseCandles.Select(candle => candle.OpenTimeUtc)),
        zone.DepartureQuality,
        zone.ZoneWidthAtr,
    };

    private static object EventFingerprint(ZoneLifecycleEvent value) => new
    {
        value.Zone.ZoneId,
        value.State,
        value.AvailableAtUtc,
        value.InvalidationReason,
    };

    private static Candle[] CreatePattern(bool arrivalRally, bool departureRally) =>
        CreateCandles(
            arrivalRally ? (5m, 10m, 4m, 9m) : (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            departureRally ? (8m, 14m, 7m, 13m) : (8m, 9m, 2m, 3m));

    private static Candle[] CreateCandles(
        params (decimal Open, decimal High, decimal Low, decimal Close)[] values) =>
        CreateCandlesFromIndex(0, values);

    private static Candle[] CreateCandlesFromIndex(
        int startIndex,
        params (decimal Open, decimal High, decimal Low, decimal Close)[] values) =>
        values.Select((value, offset) => CreateCandle(
            startIndex + offset,
            value.Open,
            value.High,
            value.Low,
            value.Close)).ToArray();

    private static readonly DateTimeOffset Start =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Instrument Instrument =
        new("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");

    private static Candle CreateCandle(
        int index,
        decimal open,
        decimal high,
        decimal low,
        decimal close)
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
            new DataProviderId("BINANCE"),
            "V1");
    }
}
