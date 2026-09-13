using System.Collections;
using System.Reflection;
using TradingBot.Analysis;
using TradingBot.Domain;
using TradingBot.Strategy;

namespace TradingBot.UnitTests.Strategy;

public sealed class SetupDetectorBoundaryTests
{
    [Fact]
    public void Detect_ConfiguredTimeframeDoesNotMatchCanonicalStream_Throws()
    {
        var candles = CreateDemandCandles(Timeframe.FromMinutes(13));
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions());
        var options = new SetupDetectionOptions(Timeframe.FromMinutes(14), maxWatchingBars: 2);

        Assert.Throws<ArgumentException>(() =>
            SetupDetector.Detect(candles, freshness, options, candles[^1].CloseTimeUtc));
    }

    [Fact]
    public void Detect_P4SourceDoesNotBelongToCanonicalStream_Throws()
    {
        var timeframe = Timeframe.FromMinutes(13);
        var candles = CreateDemandCandles(timeframe);
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions());
        var departure = candles[^1];
        var mismatched = candles.ToArray();
        mismatched[^1] = new Candle(
            departure.Instrument,
            departure.Timeframe,
            departure.OpenTimeUtc,
            departure.CloseTimeUtc,
            departure.Open,
            departure.High,
            departure.Low,
            departure.Close,
            departure.Volume,
            new DataProviderId("KRAKEN"),
            departure.SourceVersion);

        Assert.Throws<ArgumentException>(() =>
            SetupDetector.Detect(
                mismatched,
                freshness,
                new SetupDetectionOptions(timeframe, maxWatchingBars: 2),
                candles[^1].CloseTimeUtc));
    }

    [Fact]
    public void Detect_EveryTransitionFreezesRequiredVersionsOptionsAndSourceIdentity()
    {
        var timeframe = Timeframe.FromMinutes(11);
        var candles = CreateDemandCandles(
            timeframe,
            (13m, 14m, 8m, 10m));
        var p3Options = SupplyDemandOptions();
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, p3Options);
        var p12Options = new SetupDetectionOptions(timeframe, maxWatchingBars: 2);

        var result = SetupDetector.Detect(
            candles,
            freshness,
            p12Options,
            candles[^1].CloseTimeUtc);

        Assert.All(result.Events, transition =>
        {
            var evidence = transition.Evidence;
            Assert.Equal(CandleFeatureSeries.CurrentDefinitionVersion, evidence.CandleFeatureDefinitionVersion);
            Assert.Equal(SupplyDemandResult.CurrentDefinitionVersion, evidence.SupplyDemandDefinitionVersion);
            Assert.Equal(ZoneFreshnessResult.CurrentDefinitionVersion, evidence.ZoneFreshnessDefinitionVersion);
            Assert.Equal(SetupDetectionResult.CurrentDefinitionVersion, evidence.SetupDetectionDefinitionVersion);
            Assert.Same(p3Options, evidence.SupplyDemandOptions);
            Assert.Same(p12Options, evidence.SetupDetectionOptions);
            Assert.Equal(p12Options.ConfigurationFingerprint, evidence.ConfigurationFingerprint);
            Assert.Equal(timeframe, evidence.Timeframe);
            Assert.Equal(candles[0].Instrument, evidence.Instrument);
            Assert.Equal(candles[0].Provider, evidence.Provider);
            Assert.Equal(candles[0].SourceVersion, evidence.SourceVersion);
        });
    }

    [Fact]
    public void Detect_FirstTouchOnFinalWatchingBarTriggersInsteadOfExpiring()
    {
        var timeframe = Timeframe.FromMinutes(7);
        var candles = CreateDemandCandles(timeframe, (13m, 14m, 8m, 10m));
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions());

        var result = SetupDetector.Detect(
            candles,
            freshness,
            new SetupDetectionOptions(timeframe, maxWatchingBars: 1),
            candles[^1].CloseTimeUtc);
        var snapshot = Assert.Single(result.Setups);

        Assert.Equal(SetupState.Triggered, snapshot.State);
        Assert.Contains(result.Events, value => value.Kind == SetupEventKind.Triggered);
        Assert.DoesNotContain(result.Events, value => value.Kind == SetupEventKind.Expired);
    }

    [Fact]
    public void Detect_RetestedEventDoesNotCreateOrRetriggerFtbSetup()
    {
        var timeframe = Timeframe.FromMinutes(9);
        var candles = CreateDemandCandles(
            timeframe,
            (13m, 14m, 8m, 9m),
            (9m, 10m, 7m, 7m),
            (7m, 10m, 7m, 9m),
            (9m, 10m, 7m, 8m));
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions());
        Assert.Contains(freshness.Events, value => value.Kind == ZoneFreshnessEventKind.Retested);

        var result = SetupDetector.Detect(
            candles,
            freshness,
            new SetupDetectionOptions(timeframe, maxWatchingBars: 10),
            candles[^1].CloseTimeUtc);

        Assert.Single(result.Setups, value => value.Setup.Zone.ZoneId == 1);
        Assert.Single(result.Events, value =>
            value.Setup.Zone.ZoneId == 1 && value.Kind == SetupEventKind.Triggered);
        Assert.Equal(3, result.Events.Count(value => value.Setup.Zone.ZoneId == 1));
    }

    [Fact]
    public void Detect_FutureP4EventIsInvisibleAndHistoricalReconstructionMatchesPrefix()
    {
        var timeframe = Timeframe.FromMinutes(12);
        var fullCandles = CreateDemandCandles(timeframe, (13m, 14m, 8m, 10m));
        var prefixCandles = fullCandles[..3];
        var options = new SetupDetectionOptions(timeframe, maxWatchingBars: 2);
        var boundary = prefixCandles[^1].CloseTimeUtc;

        var historical = SetupDetector.Detect(
            fullCandles,
            ZoneFreshnessAnalyzer.Analyze(fullCandles, SupplyDemandOptions()),
            options,
            boundary);
        var prefix = SetupDetector.Detect(
            prefixCandles,
            ZoneFreshnessAnalyzer.Analyze(prefixCandles, SupplyDemandOptions()),
            options,
            boundary);

        AssertEquivalent(historical, prefix);
        Assert.Equal(SetupState.Watching, Assert.Single(historical.Setups).State);
        Assert.DoesNotContain(historical.Events, value => value.Kind == SetupEventKind.Triggered);
    }

    [Fact]
    public void Detect_HistoricalResultDoesNotExposeTheFullFutureP4Source()
    {
        var timeframe = Timeframe.FromMinutes(12);
        var fullCandles = CreateDemandCandles(timeframe, (13m, 14m, 8m, 10m));
        var freshness = ZoneFreshnessAnalyzer.Analyze(fullCandles, SupplyDemandOptions());
        var boundary = fullCandles[2].CloseTimeUtc;
        Assert.Contains(freshness.Events, value => value.AvailableAtUtc > boundary);

        var historical = SetupDetector.Detect(
            fullCandles,
            freshness,
            new SetupDetectionOptions(timeframe, maxWatchingBars: 2),
            boundary);

        Assert.DoesNotContain(
            typeof(SetupDetectionResult).GetProperties(BindingFlags.Instance | BindingFlags.Public),
            property => property.PropertyType == typeof(ZoneFreshnessResult));
        Assert.All(historical.Events, value => Assert.True(value.AvailableAtUtc <= boundary));
    }

    [Fact]
    public void Detect_CreatedAndWatchingOwnIndependentFrozenEvidenceSnapshots()
    {
        var timeframe = Timeframe.FromMinutes(12);
        var candles = CreateDemandCandles(timeframe);
        var result = SetupDetector.Detect(
            candles,
            ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions()),
            new SetupDetectionOptions(timeframe, maxWatchingBars: 2),
            candles[^1].CloseTimeUtc);

        var created = Assert.Single(result.Events, value => value.Kind == SetupEventKind.Created);
        var watching = Assert.Single(result.Events, value => value.Kind == SetupEventKind.Watching);

        Assert.NotSame(created.Evidence, watching.Evidence);
        Assert.Equal(created.Evidence.AvailableAtUtc, watching.Evidence.AvailableAtUtc);
        Assert.Same(created.Evidence.Zone, watching.Evidence.Zone);
        Assert.Same(created.Evidence.SourceCandle, watching.Evidence.SourceCandle);
    }

    [Fact]
    public void Detect_ReplayIsDeduplicatedAndDeterministicallyOrdered()
    {
        var timeframe = Timeframe.FromMinutes(8);
        var candles = CreateDemandCandles(timeframe, (13m, 14m, 8m, 10m));
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions());
        var options = new SetupDetectionOptions(timeframe, maxWatchingBars: 3);

        var first = SetupDetector.Detect(candles, freshness, options, candles[^1].CloseTimeUtc);
        var replay = SetupDetector.Detect(candles, freshness, options, candles[^1].CloseTimeUtc);

        AssertEquivalent(first, replay);
        Assert.Equal(first.Setups.Count, first.Setups.Select(value => value.Setup.SetupId).Distinct().Count());
        Assert.Equal(
            first.Events.Count,
            first.Events.Select(value => (value.Setup.SetupId, value.Kind, value.AvailableAtUtc)).Distinct().Count());
    }

    [Fact]
    public void Detect_MaterialConfigurationChangeChangesFingerprintAndSetupId()
    {
        var timeframe = Timeframe.FromMinutes(16);
        var candles = CreateDemandCandles(timeframe);
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions());
        var firstOptions = new SetupDetectionOptions(timeframe, maxWatchingBars: 2);
        var secondOptions = new SetupDetectionOptions(timeframe, maxWatchingBars: 3);

        var first = SetupDetector.Detect(candles, freshness, firstOptions, candles[^1].CloseTimeUtc);
        var second = SetupDetector.Detect(candles, freshness, secondOptions, candles[^1].CloseTimeUtc);

        Assert.NotEqual(firstOptions.ConfigurationFingerprint, secondOptions.ConfigurationFingerprint);
        Assert.NotEqual(Assert.Single(first.Setups).Setup.SetupId, Assert.Single(second.Setups).Setup.SetupId);
        Assert.Equal(SetupDetectionResult.CurrentDefinitionVersion, first.DefinitionVersion);
    }

    [Fact]
    public void CanonicalSetupId_MaterialP4DefinitionChangeChangesIdentity()
    {
        var timeframe = Timeframe.FromMinutes(16);
        var candles = CreateDemandCandles(timeframe);
        var supplyDemand = SupplyDemandZoneAnalyzer.Analyze(candles, SupplyDemandOptions());
        var zone = Assert.Single(supplyDemand.Zones);
        var options = new SetupDetectionOptions(timeframe, 2);

        var current = CanonicalSetupIdentity.SetupId(
            zone,
            supplyDemand,
            SetupFamily.DemandFtb,
            SetupDirection.Buy,
            options,
            ZoneFreshnessResult.CurrentDefinitionVersion);
        var changed = CanonicalSetupIdentity.SetupId(
            zone,
            supplyDemand,
            SetupFamily.DemandFtb,
            SetupDirection.Buy,
            options,
            "P4.FTB_FRESHNESS.V2");

        Assert.NotEqual(current, changed);
    }

    [Fact]
    public void Detect_NumericallyEquivalentDecimalScalesProduceTheSameSetupId()
    {
        var timeframe = Timeframe.FromMinutes(16);
        var firstCandles = CreateDemandCandles(timeframe);
        var secondCandles = new[]
        {
            CreateScaledCandle(firstCandles[0], 9.00m, 10.00m, 4.00m, 5.00m),
            CreateScaledCandle(firstCandles[1], 7.00m, 10.00m, 6.00m, 8.00m),
            CreateScaledCandle(firstCandles[2], 8.00m, 14.00m, 7.00m, 13.00m),
        };
        var firstP3Options = new SupplyDemandOptions(
            new CandleFeatureOptions(1, 1),
            baseMaxRangeAtr: 1m,
            baseMaxBodyRange: 0.5m,
            legMinBodyAtr: 0.5m);
        var secondP3Options = new SupplyDemandOptions(
            new CandleFeatureOptions(1, 1),
            baseMaxRangeAtr: 1.00m,
            baseMaxBodyRange: 0.50m,
            legMinBodyAtr: 0.50m);
        var options = new SetupDetectionOptions(timeframe, 2);

        var first = SetupDetector.Detect(
            firstCandles,
            ZoneFreshnessAnalyzer.Analyze(firstCandles, firstP3Options),
            options,
            firstCandles[^1].CloseTimeUtc);
        var second = SetupDetector.Detect(
            secondCandles,
            ZoneFreshnessAnalyzer.Analyze(secondCandles, secondP3Options),
            options,
            secondCandles[^1].CloseTimeUtc);

        Assert.Equal(
            Assert.Single(first.Setups).Setup.SetupId,
            Assert.Single(second.Setups).Setup.SetupId);
    }

    [Fact]
    public void Detect_AppendingFutureInputDoesNotMutateHistoricalEvidence()
    {
        var timeframe = Timeframe.FromMinutes(6);
        var prefix = CreateDemandCandles(timeframe);
        var options = new SetupDetectionOptions(timeframe, maxWatchingBars: 2);
        var historical = SetupDetector.Detect(
            prefix,
            ZoneFreshnessAnalyzer.Analyze(prefix, SupplyDemandOptions()),
            options,
            prefix[^1].CloseTimeUtc);
        var historicalEvents = historical.Events.ToArray();
        var full = CreateDemandCandles(timeframe, (13m, 14m, 8m, 10m));

        _ = SetupDetector.Detect(
            full,
            ZoneFreshnessAnalyzer.Analyze(full, SupplyDemandOptions()),
            options,
            full[^1].CloseTimeUtc);

        Assert.Equal(historicalEvents, historical.Events);
        Assert.All(historical.Events, value => Assert.Null(value.Evidence.FreshnessEvent));
        Assert.Throws<NotSupportedException>(() => ((IList)historical.Events).Add(null));
        Assert.Throws<NotSupportedException>(() => ((IList)historical.Setups).Clear());
    }

    [Fact]
    public void Detect_InvalidOptionsAsOfAndNullInputsFailExplicitly()
    {
        var timeframe = Timeframe.FromMinutes(10);
        var candles = CreateDemandCandles(timeframe);
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions());
        var options = new SetupDetectionOptions(timeframe, 1);

        Assert.Throws<ArgumentOutOfRangeException>(() => new SetupDetectionOptions(timeframe, 0));
        Assert.Throws<ArgumentException>(() =>
            SetupDetector.Detect(candles, freshness, options, candles[^1].CloseTimeUtc.ToOffset(TimeSpan.FromHours(1))));
        Assert.Throws<ArgumentNullException>(() => SetupDetector.Detect(null!, freshness, options, candles[^1].CloseTimeUtc));
        Assert.Throws<ArgumentNullException>(() => SetupDetector.Detect(candles, null!, options, candles[^1].CloseTimeUtc));
        Assert.Throws<ArgumentNullException>(() => SetupDetector.Detect(candles, freshness, null!, candles[^1].CloseTimeUtc));
    }

    [Fact]
    public void Detect_EmptyCanonicalInputReturnsVersionedEmptyReadOnlyResult()
    {
        var timeframe = Timeframe.FromMinutes(5);
        var candles = Array.Empty<Candle>();
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions());

        var result = SetupDetector.Detect(
            candles,
            freshness,
            new SetupDetectionOptions(timeframe, 1),
            new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero));

        Assert.Empty(result.Setups);
        Assert.Empty(result.Events);
        Assert.Equal(SetupDetectionResult.CurrentDefinitionVersion, result.DefinitionVersion);
        Assert.Throws<NotSupportedException>(() => ((IList)result.Events).Add(null));
    }

    [Fact]
    public void Detect_P4FirstTouchOnConfirmationCandle_Throws()
    {
        var timeframe = Timeframe.FromMinutes(10);
        var candles = CreateDemandCandles(timeframe);
        var canonical = ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions());
        var zone = Assert.Single(canonical.SupplyDemand.Zones);
        var malformedTouch = new ZoneFreshnessEvent(
            zone,
            ZoneFreshnessEventKind.FirstTouch,
            ZoneFreshnessState.FirstTouch,
            zone.Departure,
            0,
            1,
            ZoneContactMode.Body,
            ZoneMetric.FromValue(0m),
            true);
        var malformed = RebuildFreshness(canonical, [canonical.Events[0], malformedTouch]);

        Assert.Throws<ArgumentException>(() => SetupDetector.Detect(
            candles,
            malformed,
            new SetupDetectionOptions(timeframe, 2),
            candles[^1].CloseTimeUtc));
    }

    [Fact]
    public void Detect_P3InvalidationMissingFromP4Lifecycle_Throws()
    {
        var timeframe = Timeframe.FromMinutes(10);
        var candles = CreateDemandCandles(timeframe, (13m, 14m, 5m, 5m));
        var canonical = ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions());
        Assert.Contains(canonical.SupplyDemand.LifecycleEvents, value =>
            value.State == ZoneLifecycleState.Invalidated);
        var withoutP4Invalidation = RebuildFreshness(
            canonical,
            canonical.Events.Where(value => value.Kind != ZoneFreshnessEventKind.Invalidated).ToArray());

        Assert.Throws<ArgumentException>(() => SetupDetector.Detect(
            candles,
            withoutP4Invalidation,
            new SetupDetectionOptions(timeframe, 2),
            candles[^1].CloseTimeUtc));
    }

    private static void AssertEquivalent(SetupDetectionResult first, SetupDetectionResult second)
    {
        Assert.Equal(
            first.Setups.Select(value =>
                (value.Setup.SetupId, value.State, value.WatchingBarsObserved, value.TerminalAtUtc)),
            second.Setups.Select(value =>
                (value.Setup.SetupId, value.State, value.WatchingBarsObserved, value.TerminalAtUtc)));
        Assert.Equal(
            first.Events.Select(value =>
                (value.Setup.SetupId, value.Kind, value.State, value.AvailableAtUtc)),
            second.Events.Select(value =>
                (value.Setup.SetupId, value.Kind, value.State, value.AvailableAtUtc)));
    }

    private static ZoneFreshnessResult RebuildFreshness(
        ZoneFreshnessResult canonical,
        IReadOnlyList<ZoneFreshnessEvent> events)
    {
        var constructor = typeof(ZoneFreshnessResult).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            [typeof(SupplyDemandResult), typeof(IReadOnlyList<ZoneFreshnessSummary>), typeof(IReadOnlyList<ZoneFreshnessEvent>)],
            modifiers: null)!;
        return (ZoneFreshnessResult)constructor.Invoke(
            [canonical.SupplyDemand, canonical.Zones, Array.AsReadOnly(events.ToArray())]);
    }

    private static Candle CreateScaledCandle(
        Candle source,
        decimal open,
        decimal high,
        decimal low,
        decimal close) =>
        new(
            source.Instrument,
            source.Timeframe,
            source.OpenTimeUtc,
            source.CloseTimeUtc,
            open,
            high,
            low,
            close,
            1.00m,
            source.Provider,
            source.SourceVersion);

    private static SupplyDemandOptions SupplyDemandOptions() =>
        new(new CandleFeatureOptions(1, 1));

    private static Candle[] CreateDemandCandles(
        Timeframe timeframe,
        params (decimal Open, decimal High, decimal Low, decimal Close)[] later)
    {
        var seed = new[]
        {
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
        };
        return CreateCandles(timeframe, seed.Concat(later).ToArray());
    }

    private static Candle[] CreateCandles(
        Timeframe timeframe,
        params (decimal Open, decimal High, decimal Low, decimal Close)[] values)
    {
        var instrument = new Instrument("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");
        var start = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        return values.Select((value, index) =>
            new Candle(
                instrument,
                timeframe,
                start.Add(timeframe.Duration * index),
                start.Add(timeframe.Duration * (index + 1)),
                value.Open,
                value.High,
                value.Low,
                value.Close,
                1m,
                new DataProviderId("BINANCE"),
                "RAW.V1")).ToArray();
    }
}
