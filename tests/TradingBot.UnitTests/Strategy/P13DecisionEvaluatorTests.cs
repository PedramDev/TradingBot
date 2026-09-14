using TradingBot.Analysis;
using TradingBot.Domain;
using TradingBot.Strategy;
using TradingBot.UnitTests.Analysis;

namespace TradingBot.UnitTests.Strategy;

public sealed class P13DecisionEvaluatorTests
{
    [Fact]
    public void Evaluate_AlignedTriggeredSetupWithCompleteScoresPreservesBuyAndRanksIt()
    {
        var fixture = CreateFixture(MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var options = Options(80m, 70m);

        var result = StrategyDecisionEvaluator.Evaluate(
            fixture.Setups,
            fixture.Freshness,
            fixture.Reactions,
            fixture.Approaches,
            fixture.Context,
            options,
            fixture.DecisionTimestamp);

        var decision = Assert.Single(result.Decisions);
        Assert.Equal(StrategyDecisionType.Buy, decision.Decision);
        Assert.Equal(80m, decision.ZoneScore);
        Assert.Equal(80m, decision.ReactionScore);
        Assert.Equal(80m, decision.ApproachScore);
        Assert.Equal(80m, decision.TotalScore);
        Assert.Equal(1, decision.Rank);
        Assert.Equal([StrategyReasonCode.P13Accepted], decision.ReasonCodes);
        Assert.Equal(64, decision.DecisionId.Value.Length);
        Assert.Equal(options.ConfigurationFingerprint, decision.ConfigurationFingerprint);

        var replay = StrategyDecisionEvaluator.Evaluate(
            fixture.Setups,
            fixture.Freshness,
            fixture.Reactions,
            fixture.Approaches,
            fixture.Context,
            options,
            fixture.DecisionTimestamp);
        Assert.Equal(decision.DecisionId, Assert.Single(replay.Decisions).DecisionId);
    }

    [Fact]
    public void Evaluate_AlignedSupplySetupPreservesSellDirection()
    {
        var fixture = CreateSellFixture();

        var decision = Assert.Single(Evaluate(fixture, Options(80m, 70m)).Decisions);

        Assert.Equal(SetupDirection.Sell, decision.SetupDirection);
        Assert.Equal([StrategyReasonCode.P13Accepted], decision.ReasonCodes);
        Assert.Equal(StrategyDecisionType.Sell, decision.Decision);
        Assert.Equal(1, decision.Rank);
    }

    [Fact]
    public void Evaluate_FutureP9LifecycleCannotChangeTouchTimeDecision()
    {
        var prefixCandles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 11m, 12m),
            (12m, 13m, 10m, 11m),
            (11m, 12m, 9m, 10m),
            (10m, 11m, 7m, 8m));
        var continuation = CreateCandlesAt(
            prefixCandles[^1].CloseTimeUtc,
            (8m, 9m, 7m, 7.5m),
            (7.5m, 8m, 5m, 5m));
        var prefix = CreateFixtureFromCandles(prefixCandles);
        var full = CreateFixtureFromCandles(prefixCandles.Concat(continuation).ToArray());
        var options = Options(80m, 70m);

        var prefixDecision = Assert.Single(Evaluate(prefix, options).Decisions);
        var fullDecision = Assert.Single(Evaluate(full, options).Decisions);

        Assert.Equal(ZoneReactionState.Pending, prefixDecision.Evidence.Reaction.Classification);
        Assert.Equal(ZoneReactionState.Pending, fullDecision.Evidence.Reaction.Classification);
        Assert.Equal(prefixDecision.DecisionId, fullDecision.DecisionId);
        Assert.Equal(prefixDecision.Decision, fullDecision.Decision);
        Assert.Equal(prefixDecision.TotalScore, fullDecision.TotalScore);
        Assert.Equal(prefixDecision.ReasonCodes, fullDecision.ReasonCodes);
    }

    [Fact]
    public void CanonicalIdentity_FixedConfigurationAndDecisionVectorsAreStable()
    {
        var fixture = CreateFixture(MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var options = Options(80m, 70m);
        var decision = Assert.Single(Evaluate(fixture, options).Decisions);

        Assert.Equal(
            "563c8622b654a16fa2d776354aa2e473c39a0604980e2e18d3fb3f5c53bb11f1",
            options.ConfigurationFingerprint);
        Assert.Equal(
            "f2d48b04f0b7bf408634eb4fc57adb2ee6fe6921fa040c3da3541c6c511c9de6",
            decision.DecisionId.Value);
    }

    [Fact]
    public void ApplyRanks_DifferentProviderOrSourceVersionRestartsRankAtOne()
    {
        var fixture = CreateFixture(MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var original = Assert.Single(Evaluate(fixture, Options(80m, 70m)).Decisions);
        var otherSource = CopyDecision(
            original,
            new DecisionId(new string('a', 64)),
            new SetupId(new string('b', 64)),
            new DataProviderId("KRAKEN"),
            "V2");

        var ranked = StrategyDecisionEvaluator.ApplyRanks([original, otherSource]);

        Assert.All(ranked, decision => Assert.Equal(1, decision.Rank));
    }

    [Fact]
    public void ApplyRanks_UsesTotalComponentsThenSetupIdTieBreaks()
    {
        var fixture = CreateFixture(MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var template = Assert.Single(Evaluate(fixture, Options(80m, 70m)).Decisions);
        var lowestZone = CopyDecision(
            template, Id('1'), Setup('d'), template.Provider, "V1", 90m, 80m, 70m, 60m);
        var lowestReaction = CopyDecision(
            template, Id('2'), Setup('c'), template.Provider, "V1", 90m, 90m, 60m, 60m);
        var lowestApproach = CopyDecision(
            template, Id('3'), Setup('b'), template.Provider, "V1", 90m, 90m, 70m, 50m);
        var setupWinner = CopyDecision(
            template, Id('4'), Setup('a'), template.Provider, "V1", 90m, 90m, 70m, 60m);

        var ranked = StrategyDecisionEvaluator.ApplyRanks(
            [lowestZone, lowestReaction, lowestApproach, setupWinner]);

        Assert.Equal(
            [setupWinner.SetupId, lowestApproach.SetupId, lowestReaction.SetupId, lowestZone.SetupId],
            ranked.OrderBy(value => value.Rank).Select(value => value.SetupId));
        Assert.Equal([1, 2, 3, 4], ranked.OrderBy(value => value.Rank).Select(value => value.Rank));
    }

    [Fact]
    public void Evaluate_MaterialP9OptionChangeChangesDecisionId()
    {
        var fixture = CreateFixture(MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var changedReactionOptions = new ZoneReactionOptions(
            fixture.Freshness.SupplyDemand.Options,
            minimumRejectionWickRange: 0.5m,
            minimumRejectionCloseLocation: 0.75m,
            minimumRejectionPenetrationFraction: 0m,
            acceptanceConsecutiveCloses: 3);
        var changedReactions = ZoneReactionAnalyzer.Analyze(
            fixture.Freshness.SupplyDemand.SourceCandles,
            fixture.Freshness,
            changedReactionOptions);
        var options = Options(80m, 70m);

        var original = Assert.Single(Evaluate(fixture, options).Decisions);
        var changed = Assert.Single(Evaluate(fixture with { Reactions = changedReactions }, options).Decisions);

        Assert.NotEqual(original.DecisionId, changed.DecisionId);
    }

    [Fact]
    public void Evaluate_ZeroRangeTouchPreservesTypedReactionMissingStatus()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 11m, 12m),
            (12m, 13m, 10m, 11m),
            (11m, 12m, 9m, 10m),
            (8m, 8m, 8m, 8m));
        var fixture = CreateFixtureFromCandles(candles);

        var decision = Assert.Single(Evaluate(fixture, Options(80m, 70m)).Decisions);

        Assert.Equal(StrategyDecisionType.NoTrade, decision.Decision);
        Assert.Contains(StrategyReasonCode.P13ReactionMissing, decision.ReasonCodes);
        Assert.Equal(
            ScoringEvidenceStatus.ZeroDenominator,
            decision.Evidence.ReactionMetric.Status);
        Assert.Null(decision.Evidence.ReactionMetric.Value);
        Assert.Null(decision.TotalScore);
    }

    [Theory]
    [InlineData(ZoneMetricSelector.DepartureBodyAtr)]
    [InlineData(ZoneMetricSelector.DepartureRangeAtr)]
    [InlineData(ZoneMetricSelector.DepartureCloseBeyondBaseAtr)]
    [InlineData(ZoneMetricSelector.ZoneWidthAtr)]
    public void Evaluate_EveryZoneSelectorContributesExactlyOnce(ZoneMetricSelector selector)
    {
        var fixture = CreateFixture(MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var options = Options(80m, 70m, zoneMetric: selector);

        var decision = Assert.Single(Evaluate(fixture, options).Decisions);

        Assert.Equal(selector.ToString(), decision.Evidence.ZoneMetric.Metric);
        Assert.Equal(80m, decision.ZoneScore);
    }

    [Theory]
    [InlineData(ReactionMetricSelector.DirectionalWickRange)]
    [InlineData(ReactionMetricSelector.DirectionalCloseLocation)]
    [InlineData(ReactionMetricSelector.PenetrationFraction)]
    [InlineData(ReactionMetricSelector.InsideCloseStreak)]
    public void Evaluate_EveryReactionSelectorContributesExactlyOnce(ReactionMetricSelector selector)
    {
        var fixture = CreateFixture(MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var options = Options(80m, 70m, reactionMetric: selector);

        var decision = Assert.Single(Evaluate(fixture, options).Decisions);

        Assert.Equal(selector.ToString(), decision.Evidence.ReactionMetric.Metric);
        Assert.Equal(80m, decision.ReactionScore);
    }

    [Theory]
    [InlineData(ApproachMetricSelector.NetMovementAtr)]
    [InlineData(ApproachMetricSelector.AverageSpeedAtrPerBar)]
    [InlineData(ApproachMetricSelector.DirectionalBarFraction)]
    [InlineData(ApproachMetricSelector.AverageRangeAtr)]
    [InlineData(ApproachMetricSelector.RangeChangeRatio)]
    [InlineData(ApproachMetricSelector.RangeContractionFraction)]
    [InlineData(ApproachMetricSelector.DistanceToZoneAtr)]
    public void Evaluate_EveryApproachSelectorContributesExactlyOnce(ApproachMetricSelector selector)
    {
        var fixture = CreateFixture(MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var options = Options(80m, 70m, approachMetric: selector);

        var decision = Assert.Single(Evaluate(fixture, options).Decisions);

        Assert.Equal(selector.ToString(), decision.Evidence.ApproachMetric.Metric);
        Assert.Equal(80m, decision.ApproachScore);
    }

    internal static DecisionScoringOptions Options(
        decimal score,
        decimal threshold,
        ZoneMetricSelector zoneMetric = ZoneMetricSelector.DepartureBodyAtr,
        ReactionMetricSelector reactionMetric = ReactionMetricSelector.DirectionalCloseLocation,
        ApproachMetricSelector approachMetric = ApproachMetricSelector.NetMovementAtr)
    {
        var mapping = new ScoreMapping(
        [
            ScoreRange.Constant(null, false, null, false, score),
        ]);
        return new DecisionScoringOptions(
            Timeframe.M15,
            zoneMetric,
            mapping,
            reactionMetric,
            mapping,
            approachMetric,
            mapping,
            34m,
            33m,
            33m,
            threshold);
    }

    internal static P13Fixture CreateFixture(
        MultiTimeframeContextBuilderTests.TrendFixture trend)
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 11m, 12m),
            (12m, 13m, 10m, 11m),
            (11m, 12m, 9m, 10m),
            (10m, 11m, 7m, 8m));
        var supplyOptions = new SupplyDemandOptions(new CandleFeatureOptions(1, 1));
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, supplyOptions);
        var decisionTimestamp = freshness.Events
            .Single(value => value.Kind == ZoneFreshnessEventKind.FirstTouch)
            .AvailableAtUtc;
        var setups = SetupDetector.Detect(
            candles,
            freshness,
            new SetupDetectionOptions(Timeframe.M15, 10),
            decisionTimestamp);
        var reactions = ZoneReactionAnalyzer.Analyze(
            candles,
            freshness,
            new ZoneReactionOptions(supplyOptions));
        var approaches = ApproachQualityAnalyzer.Analyze(
            candles,
            freshness,
            new ApproachQualityOptions(supplyOptions, 3));
        var contextSource = MultiTimeframeContextBuilderTests.CreateSource(
            Timeframe.M15,
            trend);
        var context = MultiTimeframeContextBuilder.Build(
            [contextSource],
            new MultiTimeframeContextOptions([Timeframe.M15]),
            decisionTimestamp,
            new ContextSourceIdentity(
                Instrument,
                new DataProviderId("BINANCE"),
                "V1"));
        return new P13Fixture(
            setups,
            freshness,
            reactions,
            approaches,
            context,
            decisionTimestamp);
    }

    internal static P13Fixture CreateSellFixture()
    {
        var candles = CreateCandles(
            (5m, 10m, 4m, 9m),
            (7m, 10m, 6m, 8m),
            (8m, 9m, 2m, 3m),
            (3m, 5m, 2m, 4m),
            (4m, 6m, 3m, 5m),
            (5m, 6.5m, 4m, 6m),
            (6m, 8m, 5m, 7m));
        var supplyOptions = new SupplyDemandOptions(new CandleFeatureOptions(1, 1));
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, supplyOptions);
        var decisionTimestamp = freshness.Events
            .Single(value => value.Kind == ZoneFreshnessEventKind.FirstTouch)
            .AvailableAtUtc;
        var setups = SetupDetector.Detect(
            candles,
            freshness,
            new SetupDetectionOptions(Timeframe.M15, 10),
            decisionTimestamp);
        var reactions = ZoneReactionAnalyzer.Analyze(
            candles,
            freshness,
            new ZoneReactionOptions(supplyOptions));
        var approaches = ApproachQualityAnalyzer.Analyze(
            candles,
            freshness,
            new ApproachQualityOptions(supplyOptions, 3));
        var contextSource = MultiTimeframeContextBuilderTests.CreateSource(
            Timeframe.M15,
            MultiTimeframeContextBuilderTests.TrendFixture.Bearish);
        var context = MultiTimeframeContextBuilder.Build(
            [contextSource],
            new MultiTimeframeContextOptions([Timeframe.M15]),
            decisionTimestamp,
            new ContextSourceIdentity(
                Instrument,
                new DataProviderId("BINANCE"),
                "V1"));
        return new P13Fixture(
            setups,
            freshness,
            reactions,
            approaches,
            context,
            decisionTimestamp);
    }

    internal static P13Fixture CreateFixtureFromCandles(IReadOnlyList<Candle> candles)
    {
        var supplyOptions = new SupplyDemandOptions(new CandleFeatureOptions(1, 1));
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, supplyOptions);
        var decisionTimestamp = freshness.Events
            .Single(value => value.Kind == ZoneFreshnessEventKind.FirstTouch)
            .AvailableAtUtc;
        var setups = SetupDetector.Detect(
            candles,
            freshness,
            new SetupDetectionOptions(Timeframe.M15, 10),
            decisionTimestamp);
        var reactions = ZoneReactionAnalyzer.Analyze(
            candles,
            freshness,
            new ZoneReactionOptions(supplyOptions));
        var approaches = ApproachQualityAnalyzer.Analyze(
            candles,
            freshness,
            new ApproachQualityOptions(supplyOptions, 3));
        var contextSource = MultiTimeframeContextBuilderTests.CreateSource(
            Timeframe.M15,
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var context = MultiTimeframeContextBuilder.Build(
            [contextSource],
            new MultiTimeframeContextOptions([Timeframe.M15]),
            decisionTimestamp,
            new ContextSourceIdentity(
                Instrument,
                new DataProviderId("BINANCE"),
                "V1"));
        return new P13Fixture(
            setups,
            freshness,
            reactions,
            approaches,
            context,
            decisionTimestamp);
    }

    internal static StrategyDecisionResult Evaluate(
        P13Fixture fixture,
        DecisionScoringOptions options) => StrategyDecisionEvaluator.Evaluate(
            fixture.Setups,
            fixture.Freshness,
            fixture.Reactions,
            fixture.Approaches,
            fixture.Context,
            options,
            fixture.DecisionTimestamp);

    private static StrategyDecision CopyDecision(
        StrategyDecision source,
        DecisionId decisionId,
        SetupId setupId,
        DataProviderId provider,
        string sourceVersion,
        decimal? totalScore = null,
        decimal? zoneScore = null,
        decimal? reactionScore = null,
        decimal? approachScore = null) => new(
            decisionId,
            setupId,
            source.SetupDirection,
            source.Instrument,
            provider,
            sourceVersion,
            source.EntryTimeframe,
            source.DecisionTimestamp,
            source.Decision,
            source.HardGateResults,
            zoneScore ?? source.ZoneScore,
            reactionScore ?? source.ReactionScore,
            approachScore ?? source.ApproachScore,
            totalScore ?? source.TotalScore,
            source.MinimumAcceptanceScore,
            source.ReasonCodes,
            null,
            source.Evidence,
            source.Options);

    private static DecisionId Id(char value) => new(new string(value, 64));

    private static SetupId Setup(char value) => new(new string(value, 64));

    internal static Candle[] CreateCandles(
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

    private static Candle[] CreateCandlesAt(
        DateTimeOffset start,
        params (decimal Open, decimal High, decimal Low, decimal Close)[] values) =>
        values.Select((value, index) =>
        {
            var openTime = start.AddMinutes(index * 15);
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

    internal sealed record P13Fixture(
        SetupDetectionResult Setups,
        ZoneFreshnessResult Freshness,
        ZoneReactionResult Reactions,
        ApproachQualityResult Approaches,
        MultiTimeframeContextResult Context,
        DateTimeOffset DecisionTimestamp);

    private static readonly DateTimeOffset Start =
        new(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);

    internal static readonly Instrument Instrument =
        new("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");
}
