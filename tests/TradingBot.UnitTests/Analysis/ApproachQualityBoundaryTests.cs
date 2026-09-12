using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.UnitTests.Analysis;

public sealed class ApproachQualityBoundaryTests
{
    [Fact]
    public void Analyze_SupplyApproachUsesUpwardDirectionAndExactMetricFormulas()
    {
        var candles = CreateCandles(
            (5m, 10m, 4m, 9m),
            (7m, 10m, 6m, 8m),
            (8m, 9m, 2m, 3m),
            (3m, 5m, 2m, 4m),
            (4m, 6m, 3m, 5m),
            (5m, 6.5m, 4m, 6m),
            (6m, 8m, 5m, 7m));

        var observation = Assert.Single(ApproachQualityAnalyzer.Analyze(
            candles,
            Options(3)).Observations);

        Assert.Equal(SupplyDemandZoneType.Supply, observation.Zone.Type);
        Assert.Equal(1.2m, observation.NetMovementAtr.Value);
        Assert.Equal(0.4m, observation.AverageSpeedAtrPerBar.Value);
        Assert.Equal(1m, observation.DirectionalBarFraction.Value);
        Assert.Equal(1m, observation.AverageRangeAtr.Value);
        Assert.Equal(2.5m / 3m, observation.RangeChangeRatio.Value);
        Assert.Equal(0.5m, observation.RangeContractionFraction.Value);
        Assert.Equal(0.4m, observation.DistanceToZoneAtr.Value);
    }

    [Fact]
    public void Analyze_MovementAwayFromDemandRemainsSignedAndDojiIsNotDirectional()
    {
        var candles = DemandFixture(
            (9m, 10m, 8.5m, 9.5m),
            (10.5m, 11m, 9m, 10.5m),
            (10.5m, 12m, 10m, 11.5m),
            (11.5m, 12m, 7m, 8m));

        var observation = Assert.Single(ApproachQualityAnalyzer.Analyze(
            candles,
            Options(3)).Observations);

        Assert.Equal(-1.25m, observation.NetMovementAtr.Value);
        Assert.Equal(-1.25m / 3m, observation.AverageSpeedAtrPerBar.Value);
        Assert.Equal(0m, observation.DirectionalBarFraction.Value);
        Assert.Equal(1.75m, observation.DistanceToZoneAtr.Value);
    }

    [Fact]
    public void Analyze_TouchCandleOhlcDoesNotEnterFixedWindowMetrics()
    {
        var first = DemandFixture(
            (13m, 14m, 11m, 12m),
            (12m, 13m, 10m, 11m),
            (11m, 12m, 9m, 10m),
            (10m, 11m, 7m, 8m));
        var second = first.ToArray();
        second[^1] = CreateCandle(6, 20m, 21m, 7m, 9m);
        var options = Options(3);

        var firstObservation = Assert.Single(ApproachQualityAnalyzer.Analyze(first, options).Observations);
        var secondObservation = Assert.Single(ApproachQualityAnalyzer.Analyze(second, options).Observations);

        Assert.Equal(firstObservation.Window, secondObservation.Window);
        Assert.Equal(MetricProjection(firstObservation), MetricProjection(secondObservation));
        Assert.DoesNotContain(first[^1], firstObservation.Window);
        Assert.DoesNotContain(second[^1], secondObservation.Window);
    }

    [Fact]
    public void Analyze_WindowAtOrBeforeZoneConfirmationIsTypedInsufficient()
    {
        var candles = DemandFixture((13m, 14m, 7m, 8m));

        var observation = Assert.Single(ApproachQualityAnalyzer.Analyze(
            candles,
            Options(3)).Observations);

        Assert.Empty(observation.Window);
        Assert.Null(observation.WindowAvailableAtUtc);
        Assert.All(AllMetrics(observation), value =>
            Assert.Equal(FeatureValueStatus.InsufficientHistory, value.Status));
    }

    [Fact]
    public void Analyze_ZeroReferenceAtrPreservesZeroDenominatorForNormalizedMetrics()
    {
        var candles = DemandFixture(
            (13m, 13m, 13m, 13m),
            (13m, 13m, 13m, 13m),
            (13m, 13m, 13m, 13m),
            (13m, 14m, 7m, 8m));

        var observation = Assert.Single(ApproachQualityAnalyzer.Analyze(
            candles,
            Options(3)).Observations);

        Assert.Equal(FeatureValueStatus.ZeroDenominator, observation.NetMovementAtr.Status);
        Assert.Equal(FeatureValueStatus.ZeroDenominator, observation.AverageSpeedAtrPerBar.Status);
        Assert.Equal(FeatureValueStatus.ZeroDenominator, observation.AverageRangeAtr.Status);
        Assert.Equal(FeatureValueStatus.ZeroDenominator, observation.RangeChangeRatio.Status);
        Assert.Equal(FeatureValueStatus.ZeroDenominator, observation.DistanceToZoneAtr.Status);
        Assert.Equal(FeatureValueStatus.Available, observation.RangeContractionFraction.Status);
        Assert.Equal(0m, observation.RangeContractionFraction.Value);
    }

    [Fact]
    public void Analyze_ZeroFirstRangeOnlyMakesRangeChangeUnavailable()
    {
        var candles = DemandFixture(
            (13m, 13m, 13m, 13m),
            (13m, 14m, 11m, 12m),
            (12m, 13m, 10m, 11m),
            (11m, 12m, 7m, 8m));

        var observation = Assert.Single(ApproachQualityAnalyzer.Analyze(
            candles,
            Options(3)).Observations);

        Assert.Equal(FeatureValueStatus.ZeroDenominator, observation.RangeChangeRatio.Status);
        Assert.Equal(FeatureValueStatus.Available, observation.NetMovementAtr.Status);
        Assert.Equal(FeatureValueStatus.Available, observation.AverageSpeedAtrPerBar.Status);
        Assert.Equal(FeatureValueStatus.Available, observation.DistanceToZoneAtr.Status);
    }

    [Fact]
    public void Analyze_OneBarWindowHasTypedInsufficientContraction()
    {
        var candles = DemandFixture(
            (13m, 14m, 11m, 12m),
            (12m, 13m, 7m, 8m));

        var observation = Assert.Single(ApproachQualityAnalyzer.Analyze(
            candles,
            Options(1)).Observations);

        Assert.Single(observation.Window);
        Assert.Equal(FeatureValueStatus.InsufficientHistory, observation.RangeContractionFraction.Status);
        Assert.Equal(1m, observation.RangeChangeRatio.Value);
        Assert.Equal(1m, observation.DirectionalBarFraction.Value);
    }

    [Fact]
    public void Analyze_EqualAdjacentRangesAreNotContractions()
    {
        var candles = DemandFixture(
            (13m, 14m, 11m, 12m),
            (12m, 13m, 10m, 11m),
            (11m, 12m, 9m, 10m),
            (10m, 11m, 7m, 8m));

        var observation = Assert.Single(ApproachQualityAnalyzer.Analyze(
            candles,
            Options(3)).Observations);

        Assert.Equal(0m, observation.RangeContractionFraction.Value);
    }

    [Fact]
    public void Analyze_EachP4TouchGetsOneChronologicallyOrderedObservation()
    {
        var candles = DemandFixture(
            (13m, 14m, 7m, 7m),
            (7m, 10m, 7m, 9m),
            (9m, 10m, 7m, 7m));

        var result = ApproachQualityAnalyzer.Analyze(candles, Options(1));

        Assert.Collection(
            result.Observations,
            first =>
            {
                Assert.True(first.IsFtb);
                Assert.Equal(1, first.TouchOrdinal);
                Assert.Equal(FeatureValueStatus.InsufficientHistory, first.NetMovementAtr.Status);
            },
            second =>
            {
                Assert.False(second.IsFtb);
                Assert.Equal(2, second.TouchOrdinal);
                Assert.Equal(candles[4], Assert.Single(second.Window));
            });
        Assert.True(result.Observations[0].AvailableAtUtc < result.Observations[1].AvailableAtUtc);
    }

    [Fact]
    public void Analyze_AppendingFutureCandlesDoesNotRewriteExistingObservation()
    {
        var full = DemandFixture(
            (13m, 14m, 11m, 12m),
            (12m, 13m, 10m, 11m),
            (11m, 12m, 9m, 10m),
            (10m, 11m, 7m, 8m),
            (8m, 9m, 7m, 7.5m));
        var options = Options(3);

        var prefix = ApproachQualityAnalyzer.Analyze(full[..7], options);
        var complete = ApproachQualityAnalyzer.Analyze(full, options);

        Assert.Equal(
            prefix.Observations.Select(ObservationProjection),
            complete.Observations
                .Where(value => value.AvailableAtUtc <= full[6].CloseTimeUtc)
                .Select(ObservationProjection));
    }

    [Fact]
    public void Analyze_IsRepeatableVersionedAndReadOnly()
    {
        var candles = DemandFixture(
            (13m, 14m, 11m, 12m),
            (12m, 13m, 10m, 11m),
            (11m, 12m, 9m, 10m),
            (10m, 11m, 7m, 8m));
        var options = Options(3);

        var first = ApproachQualityAnalyzer.Analyze(candles, options);
        var second = ApproachQualityAnalyzer.Analyze(candles, options);
        var observation = Assert.Single(first.Observations);

        Assert.Same(options, first.Options);
        Assert.Equal(ApproachQualityResult.CurrentDefinitionVersion, first.DefinitionVersion);
        Assert.Equal(CandleFeatureSeries.CurrentDefinitionVersion, first.CandleFeatureDefinitionVersion);
        Assert.Equal(SupplyDemandResult.CurrentDefinitionVersion, first.SupplyDemandDefinitionVersion);
        Assert.Equal(ZoneFreshnessResult.CurrentDefinitionVersion, first.ZoneFreshnessDefinitionVersion);
        Assert.Equal(first.Observations.Select(ObservationProjection), second.Observations.Select(ObservationProjection));
        Assert.True(((ICollection<ApproachQualityObservation>)first.Observations).IsReadOnly);
        Assert.True(((ICollection<Candle>)observation.Window).IsReadOnly);
        Assert.Throws<NotSupportedException>(() =>
            ((ICollection<ApproachQualityObservation>)first.Observations).Add(observation));
        Assert.Throws<NotSupportedException>(() =>
            ((ICollection<Candle>)observation.Window).Add(candles[0]));
    }

    [Fact]
    public void Analyze_EmptyInputIsVersionedAndInvalidInputsFailExplicitly()
    {
        var options = Options(3);
        var empty = ApproachQualityAnalyzer.Analyze([], options);
        var candles = DemandFixture((13m, 14m, 7m, 8m));
        var otherProvider = CreateCandle(1, 7m, 10m, 6m, 8m, new DataProviderId("OTHER"));

        Assert.Empty(empty.Observations);
        Assert.Same(options, empty.Options);
        Assert.True(((ICollection<ApproachQualityObservation>)empty.Observations).IsReadOnly);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ApproachQualityOptions(lookbackBars: 0));
        Assert.Throws<ArgumentNullException>(() => ApproachQualityAnalyzer.Analyze(null!));
        Assert.Throws<ArgumentException>(() => ApproachQualityAnalyzer.Analyze([candles[0], candles[2]]));
        Assert.Throws<ArgumentException>(() => ApproachQualityAnalyzer.Analyze([candles[1], candles[0]]));
        Assert.Throws<ArgumentException>(() => ApproachQualityAnalyzer.Analyze([candles[0], candles[0]]));
        Assert.Throws<ArgumentException>(() => ApproachQualityAnalyzer.Analyze([candles[0], otherProvider]));
    }

    [Fact]
    public void Analyze_DecimalExtremeOffsetDoesNotOverflow()
    {
        var offset = decimal.MaxValue - 20m;
        var candles = CreateCandles(
            (offset + 9m, offset + 10m, offset + 4m, offset + 5m),
            (offset + 7m, offset + 10m, offset + 6m, offset + 8m),
            (offset + 8m, offset + 14m, offset + 7m, offset + 13m),
            (offset + 13m, offset + 14m, offset + 11m, offset + 12m),
            (offset + 12m, offset + 13m, offset + 10m, offset + 11m),
            (offset + 11m, offset + 12m, offset + 9m, offset + 10m),
            (offset + 10m, offset + 11m, offset + 7m, offset + 8m));

        var exception = Record.Exception(() => ApproachQualityAnalyzer.Analyze(candles, Options(3)));

        Assert.Null(exception);
    }

    private static IEnumerable<FeatureValue> AllMetrics(ApproachQualityObservation value) =>
    [
        value.NetMovementAtr,
        value.AverageSpeedAtrPerBar,
        value.DirectionalBarFraction,
        value.AverageRangeAtr,
        value.RangeChangeRatio,
        value.RangeContractionFraction,
        value.DistanceToZoneAtr,
    ];

    private static object MetricProjection(ApproachQualityObservation value) => new
    {
        value.NetMovementAtr,
        value.AverageSpeedAtrPerBar,
        value.DirectionalBarFraction,
        value.AverageRangeAtr,
        value.RangeChangeRatio,
        value.RangeContractionFraction,
        value.DistanceToZoneAtr,
    };

    private static object ObservationProjection(ApproachQualityObservation value) => new
    {
        value.Zone.ZoneId,
        value.TouchOrdinal,
        value.IsFtb,
        value.AvailableAtUtc,
        value.WindowAvailableAtUtc,
        Window = string.Join(",", value.Window.Select(candle => candle.CloseTimeUtc.ToString("O"))),
        Metrics = MetricProjection(value),
    };

    private static ApproachQualityOptions Options(int lookbackBars) => new(
        supplyDemandOptions: new SupplyDemandOptions(
            featureOptions: new CandleFeatureOptions(1, 1)),
        lookbackBars: lookbackBars);

    private static Candle[] DemandFixture(
        params (decimal Open, decimal High, decimal Low, decimal Close)[] later) =>
        CreateCandles([
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            .. later,
        ]);

    private static readonly DateTimeOffset Start =
        new(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);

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
        DataProviderId? provider = null)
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
            provider ?? new DataProviderId("BINANCE"),
            "V1");
    }
}
