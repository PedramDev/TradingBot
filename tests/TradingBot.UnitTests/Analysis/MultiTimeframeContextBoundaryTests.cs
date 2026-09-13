using TradingBot.Analysis;
using TradingBot.Domain;
using System.Reflection;

namespace TradingBot.UnitTests.Analysis;

public sealed class MultiTimeframeContextBoundaryTests
{
    [Fact]
    public void Build_StillOpenHigherTimeframeCandleDoesNotContributeFinalState()
    {
        var source = MultiTimeframeContextBuilderTests.CreateSource(
            Timeframe.H4,
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish,
            trendConfirmationBars: 2);
        var asOfUtc = source.Candles[^1].CloseTimeUtc.AddTicks(-1);
        var options = new MultiTimeframeContextOptions([Timeframe.H4]);

        var result = MultiTimeframeContextBuilder.Build([source], options, asOfUtc);

        var slice = Assert.Single(result.Slices);
        var regime = Assert.IsType<MarketRegimePoint>(slice.Regime);
        Assert.Equal(source.Candles[^2], slice.LatestClosedCandle);
        Assert.Equal(source.Regime!.Points[^2], regime);
        Assert.Equal(TimeframeDirectionalState.Neutral, slice.Direction);
        Assert.Equal(MultiTimeframeRelationship.Neutral, result.Relationship);
        Assert.True(regime.AvailableAtUtc <= asOfUtc);
        Assert.True(source.Regime.Points[^1].AvailableAtUtc > asOfUtc);
    }

    [Fact]
    public void Build_StateAvailableExactlyAtAsOfIsVisible()
    {
        var source = MultiTimeframeContextBuilderTests.CreateSource(
            Timeframe.H4,
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish,
            trendConfirmationBars: 2);
        var asOfUtc = source.Candles[^1].CloseTimeUtc;

        var result = MultiTimeframeContextBuilder.Build(
            [source],
            new MultiTimeframeContextOptions([Timeframe.H4]),
            asOfUtc);

        var slice = Assert.Single(result.Slices);
        Assert.Equal(source.Candles[^1], slice.LatestClosedCandle);
        Assert.Equal(source.Regime!.Points[^1], slice.Regime);
        Assert.Equal(TimeframeDirectionalState.Bullish, slice.Direction);
        Assert.Equal(MultiTimeframeRelationship.AlignedBullish, result.Relationship);
        Assert.Equal(asOfUtc, slice.SourceStateAvailableAtUtc);
    }

    [Fact]
    public void Build_HistoricalReconstructionIgnoresFutureCanonicalInputs()
    {
        var full = MultiTimeframeContextBuilderTests.CreateSource(
            Timeframe.H4,
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish,
            trendConfirmationBars: 2);
        var prefixCandles = full.Candles.Take(full.Candles.Count - 1).ToArray();
        var prefix = new TimeframeContextSource(
            Timeframe.H4,
            prefixCandles,
            MarketRegimeAnalyzer.Analyze(
                prefixCandles,
                MultiTimeframeContextBuilderTests.RegimeOptions(2)));
        var asOfUtc = prefixCandles[^1].CloseTimeUtc;
        var options = new MultiTimeframeContextOptions([Timeframe.H4]);

        var fromFull = MultiTimeframeContextBuilder.Build([full], options, asOfUtc);
        var fromPrefix = MultiTimeframeContextBuilder.Build([prefix], options, asOfUtc);

        Assert.Equal(ResultProjection(fromPrefix), ResultProjection(fromFull));
    }

    [Fact]
    public void Build_ReconstructsP2AndP6StateFromAuthoritativeAvailabilityEvents()
    {
        var values = new[]
        {
            (10m, 11m, 9m, 10m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m),
            (14m, 16m, 13m, 14m),
        };
        var candles = MultiTimeframeContextBuilderTests.CreateCandles(Timeframe.M15, values);
        var swingOptions = MultiTimeframeContextBuilderTests.SwingOptions();
        var structure = SwingStructureAnalyzer.Analyze(candles, swingOptions);
        var liquidity = LiquiditySweepAnalyzer.Analyze(
            candles,
            new LiquiditySweepOptions(swingOptions, includePreviousDayLevels: false));
        var regime = MarketRegimeAnalyzer.Analyze(
            candles,
            MultiTimeframeContextBuilderTests.RegimeOptions());
        var source = new TimeframeContextSource(
            Timeframe.M15,
            candles,
            regime,
            structure,
            liquidity);
        var options = new MultiTimeframeContextOptions([Timeframe.M15]);
        var creationAtUtc = candles[2].CloseTimeUtc;

        var atCreation = MultiTimeframeContextBuilder.Build([source], options, creationAtUtc);
        var afterSweep = MultiTimeframeContextBuilder.Build([source], options, candles[3].CloseTimeUtc);

        var creationSlice = Assert.Single(atCreation.Slices);
        Assert.Equal(creationAtUtc, creationSlice.LatestConfirmedHigh!.ConfirmedAtUtc);
        Assert.All(
            creationSlice.LiquidityStates,
            value => Assert.True(value.AvailableAtUtc <= creationAtUtc));
        var highCreated = Assert.Single(creationSlice.LiquidityStates, value =>
            value.LowerBound == 15m);
        Assert.Equal(LiquidityEventKind.Created, highCreated.Kind);
        Assert.Equal(LiquidityLevelState.Active, highCreated.State);

        var sweptHigh = Assert.Single(afterSweep.Slices[0].LiquidityStates, value =>
            value.LiquidityLevelId == highCreated.LiquidityLevelId);
        Assert.Equal(LiquidityEventKind.Swept, sweptHigh.Kind);
        Assert.Equal(LiquidityLevelState.Swept, sweptHigh.State);
        Assert.Equal(candles[3].CloseTimeUtc, sweptHigh.AvailableAtUtc);
    }

    [Fact]
    public void Build_CandleWithoutValidDirectionalStateRemainsMissingNotNeutral()
    {
        var candles = MultiTimeframeContextBuilderTests.CreateCandles(
            Timeframe.FromMinutes(30),
            [(10m, 11m, 9m, 10m)]);
        var source = new TimeframeContextSource(Timeframe.FromMinutes(30), candles);

        var result = MultiTimeframeContextBuilder.Build(
            [source],
            new MultiTimeframeContextOptions([Timeframe.FromMinutes(30)]),
            candles[0].CloseTimeUtc);

        var slice = Assert.Single(result.Slices);
        Assert.Equal(TimeframeDirectionalState.Missing, slice.Direction);
        Assert.Equal(TimeframeContextSliceStatus.InsufficientData, slice.Status);
        Assert.Equal(MultiTimeframeRelationship.InsufficientData, result.Relationship);
        Assert.Equal(candles[0], slice.LatestClosedCandle);
    }

    [Fact]
    public void Build_IsRepeatableVersionedAndReadOnly()
    {
        var source = MultiTimeframeContextBuilderTests.CreateSource(
            Timeframe.FromMinutes(30),
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var configured = new[] { Timeframe.FromMinutes(30) };
        var options = new MultiTimeframeContextOptions(configured);
        configured[0] = Timeframe.H4;

        var first = MultiTimeframeContextBuilder.Build(
            [source], options, MultiTimeframeContextBuilderTests.AsOfUtc);
        var second = MultiTimeframeContextBuilder.Build(
            [source], options, MultiTimeframeContextBuilderTests.AsOfUtc);

        Assert.Equal(ResultProjection(first), ResultProjection(second));
        Assert.Equal(Timeframe.FromMinutes(30), Assert.Single(options.Timeframes));
        Assert.Same(options, first.Options);
        Assert.Equal(MultiTimeframeContextResult.CurrentDefinitionVersion, first.DefinitionVersion);
        Assert.Equal(CandleFeatureSeries.CurrentDefinitionVersion, first.CandleFeatureDefinitionVersion);
        Assert.Equal(SwingStructureResult.CurrentDefinitionVersion, first.SwingDefinitionVersion);
        Assert.Equal(LiquiditySweepResult.CurrentDefinitionVersion, first.LiquidityDefinitionVersion);
        Assert.Equal(MarketRegimeSeries.CurrentDefinitionVersion, first.MarketRegimeDefinitionVersion);
        var slice = Assert.Single(first.Slices);
        Assert.Equal(MultiTimeframeContextResult.CurrentDefinitionVersion, slice.ContextDefinitionVersion);
        Assert.Equal(CandleFeatureSeries.CurrentDefinitionVersion, slice.CandleFeatureDefinitionVersion);
        Assert.Equal(SwingStructureResult.CurrentDefinitionVersion, slice.SwingDefinitionVersion);
        Assert.Equal(LiquiditySweepResult.CurrentDefinitionVersion, slice.LiquidityDefinitionVersion);
        Assert.Equal(MarketRegimeSeries.CurrentDefinitionVersion, slice.MarketRegimeDefinitionVersion);
        Assert.Same(source.Regime!.Options, slice.MarketRegimeOptions);
        Assert.Null(slice.SwingStructureOptions);
        Assert.Null(slice.LiquiditySweepOptions);
        Assert.True(((ICollection<Timeframe>)options.Timeframes).IsReadOnly);
        Assert.True(((ICollection<TimeframeContextSlice>)first.Slices).IsReadOnly);
        Assert.True(((ICollection<Candle>)source.Candles).IsReadOnly);
        Assert.True(((ICollection<LiquidityLifecycleEvent>)first.Slices[0].LiquidityStates).IsReadOnly);
        Assert.Throws<NotSupportedException>(() =>
            ((ICollection<TimeframeContextSlice>)first.Slices).Add(first.Slices[0]));
    }

    [Fact]
    public void ConfigurationAndSourcesRejectAmbiguousOrIncoherentInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new MultiTimeframeContextOptions(null!));
        Assert.Throws<ArgumentException>(() => new MultiTimeframeContextOptions([]));
        Assert.Throws<ArgumentException>(() => new MultiTimeframeContextOptions(
            [Timeframe.H1, Timeframe.M15]));
        Assert.Throws<ArgumentException>(() => new MultiTimeframeContextOptions(
            [Timeframe.H1, Timeframe.H1]));

        var m15 = MultiTimeframeContextBuilderTests.CreateSource(
            Timeframe.M15,
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var h1 = MultiTimeframeContextBuilderTests.CreateSource(
            Timeframe.H1,
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var options = new MultiTimeframeContextOptions([Timeframe.M15, Timeframe.H1]);

        Assert.Throws<ArgumentNullException>(() => MultiTimeframeContextBuilder.Build(
            null!, options, MultiTimeframeContextBuilderTests.AsOfUtc));
        Assert.Throws<ArgumentNullException>(() => MultiTimeframeContextBuilder.Build(
            [m15], null!, MultiTimeframeContextBuilderTests.AsOfUtc));
        Assert.Throws<ArgumentException>(() => MultiTimeframeContextBuilder.Build(
            [m15], options, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(1))));
        Assert.Throws<ArgumentException>(() => MultiTimeframeContextBuilder.Build(
            [m15, m15], options, MultiTimeframeContextBuilderTests.AsOfUtc));
        Assert.Throws<ArgumentException>(() => MultiTimeframeContextBuilder.Build(
            [h1], new MultiTimeframeContextOptions([Timeframe.M15]), MultiTimeframeContextBuilderTests.AsOfUtc));

        var otherInstrument = new Instrument("BINANCE", "ETHUSDT", "ETH", "USDT", "SPOT");
        var otherCandles = MultiTimeframeContextBuilderTests.CreateCandles(
            Timeframe.H1,
            MultiTimeframeContextBuilderTests.Values(MultiTimeframeContextBuilderTests.TrendFixture.Bullish),
            otherInstrument);
        var other = new TimeframeContextSource(
            Timeframe.H1,
            otherCandles,
            MarketRegimeAnalyzer.Analyze(otherCandles, MultiTimeframeContextBuilderTests.RegimeOptions()));
        Assert.Throws<ArgumentException>(() => MultiTimeframeContextBuilder.Build(
            [m15, other], options, MultiTimeframeContextBuilderTests.AsOfUtc));

        Assert.Throws<ArgumentException>(() => new TimeframeContextSource(
            Timeframe.H1,
            m15.Candles));
        Assert.Throws<ArgumentException>(() => new TimeframeContextSource(
            Timeframe.M15,
            m15.Candles.Reverse().ToArray()));

        var foreignCandles = MultiTimeframeContextBuilderTests.CreateCandles(
            Timeframe.M15,
            MultiTimeframeContextBuilderTests.Values(MultiTimeframeContextBuilderTests.TrendFixture.Bullish),
            otherInstrument);
        var foreignRegime = MarketRegimeAnalyzer.Analyze(
            foreignCandles,
            MultiTimeframeContextBuilderTests.RegimeOptions());
        Assert.Throws<ArgumentException>(() => new TimeframeContextSource(
            Timeframe.M15,
            m15.Candles,
            foreignRegime));
    }

    [Fact]
    public void Source_RejectsStructureEventWhoseTargetIsNotCanonicalOrAvailableAtTrigger()
    {
        var values = new[]
        {
            (10m, 11m, 9m, 10m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m),
            (14m, 16m, 13m, 14m),
        };
        var candles = MultiTimeframeContextBuilderTests.CreateCandles(Timeframe.M15, values);
        var canonical = SwingStructureAnalyzer.Analyze(
            candles,
            MultiTimeframeContextBuilderTests.SwingOptions());
        var foreignInstrument = new Instrument("BINANCE", "ETHUSDT", "ETH", "USDT", "SPOT");
        var foreignCandles = MultiTimeframeContextBuilderTests.CreateCandles(
            Timeframe.M15,
            values,
            foreignInstrument);
        var foreign = SwingStructureAnalyzer.Analyze(
            foreignCandles,
            MultiTimeframeContextBuilderTests.SwingOptions());
        var malformedEvent = new StructureEvent(
            StructureEventKind.Bos,
            StructureDirection.Bullish,
            foreign.Swings[0],
            candles[3]);
        var malformed = CreateInternal<SwingStructureResult>(
            canonical.Options,
            canonical.Swings,
            canonical.StateTransitions,
            Array.AsReadOnly(new[] { malformedEvent }));

        Assert.Throws<ArgumentException>(() => new TimeframeContextSource(
            Timeframe.M15,
            candles,
            structure: malformed));
    }

    [Fact]
    public void Source_RejectsLiquidityEventWithoutCanonicalLevelMembership()
    {
        var values = new[]
        {
            (10m, 11m, 9m, 10m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m),
        };
        var candles = MultiTimeframeContextBuilderTests.CreateCandles(Timeframe.M15, values);
        var canonical = LiquiditySweepAnalyzer.Analyze(
            candles,
            new LiquiditySweepOptions(
                MultiTimeframeContextBuilderTests.SwingOptions(),
                includePreviousDayLevels: false));
        var malformedEvent = new LiquidityLifecycleEvent(
            999,
            LiquidityEventKind.Created,
            LiquidityLevelState.Active,
            candles[2].CloseTimeUtc,
            15m,
            15m,
            1);
        var malformed = CreateInternal<LiquiditySweepResult>(
            canonical.Options,
            canonical.Levels,
            Array.AsReadOnly(canonical.Events.Append(malformedEvent).ToArray()));

        Assert.Throws<ArgumentException>(() => new TimeframeContextSource(
            Timeframe.M15,
            candles,
            liquidity: malformed));
    }

    [Fact]
    public void Source_RejectsLiquidityCreationWhoseGeometryDoesNotMatchInitialProvenance()
    {
        var values = new[]
        {
            (10m, 11m, 9m, 10m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m),
        };
        var candles = MultiTimeframeContextBuilderTests.CreateCandles(Timeframe.M15, values);
        var canonical = LiquiditySweepAnalyzer.Analyze(
            candles,
            new LiquiditySweepOptions(
                MultiTimeframeContextBuilderTests.SwingOptions(),
                includePreviousDayLevels: false));
        var malformedEvents = canonical.Events
            .Select(value => value.Kind == LiquidityEventKind.Created
                ? value with { LowerBound = value.LowerBound - 1m, SourceCount = value.SourceCount + 1 }
                : value)
            .ToArray();
        var malformed = CreateInternal<LiquiditySweepResult>(
            canonical.Options,
            canonical.Levels,
            Array.AsReadOnly(malformedEvents));

        Assert.Throws<ArgumentException>(() => new TimeframeContextSource(
            Timeframe.M15,
            candles,
            liquidity: malformed));
    }

    [Fact]
    public void Source_RejectsLiquidityEventAfterTerminalState()
    {
        var values = new[]
        {
            (10m, 11m, 9m, 10m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m),
            (14m, 16m, 13m, 14m),
            (14m, 14.5m, 13m, 14m),
        };
        var candles = MultiTimeframeContextBuilderTests.CreateCandles(Timeframe.M15, values);
        var canonical = LiquiditySweepAnalyzer.Analyze(
            candles,
            new LiquiditySweepOptions(
                MultiTimeframeContextBuilderTests.SwingOptions(),
                includePreviousDayLevels: false));
        var terminal = Assert.Single(canonical.Events, value =>
            value.Kind == LiquidityEventKind.Swept && value.UpperBound == 15m);
        var malformedEvent = terminal with
        {
            Kind = LiquidityEventKind.Extended,
            State = LiquidityLevelState.Active,
            AvailableAtUtc = candles[4].CloseTimeUtc,
        };
        var malformed = CreateInternal<LiquiditySweepResult>(
            canonical.Options,
            canonical.Levels,
            Array.AsReadOnly(canonical.Events.Append(malformedEvent).ToArray()));

        Assert.Throws<ArgumentException>(() => new TimeframeContextSource(
            Timeframe.M15,
            candles,
            liquidity: malformed));
    }

    private static object ResultProjection(MultiTimeframeContextResult result) => new
    {
        result.AsOfUtc,
        result.Relationship,
        Slices = string.Join("|", result.Slices.Select(SliceProjection)),
    };

    private static string SliceProjection(TimeframeContextSlice slice) => string.Join(
        ";",
        slice.Timeframe.Minutes,
        slice.AsOfUtc.ToString("O"),
        slice.Status,
        slice.Direction,
        slice.SourceStateAvailableAtUtc?.ToString("O"),
        slice.LatestClosedCandle?.CloseTimeUtc.ToString("O"),
        slice.Regime?.AvailableAtUtc.ToString("O"),
        slice.LatestConfirmedHigh?.AvailableAtUtc.ToString("O"),
        slice.LatestConfirmedLow?.AvailableAtUtc.ToString("O"),
        slice.StructureState?.AvailableAtUtc.ToString("O"),
        slice.StructureEvent?.AvailableAtUtc.ToString("O"),
        string.Join(",", slice.LiquidityStates.Select(value =>
            $"{value.LiquidityLevelId}:{value.Kind}:{value.State}:{value.AvailableAtUtc:O}")));

    private static T CreateInternal<T>(params object[] arguments) where T : class =>
        (T)(Activator.CreateInstance(
            typeof(T),
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            args: arguments,
            culture: null) ?? throw new InvalidOperationException($"Could not construct {typeof(T).Name}."));
}
