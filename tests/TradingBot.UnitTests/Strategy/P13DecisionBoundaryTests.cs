using TradingBot.Analysis;
using TradingBot.Domain;
using TradingBot.Strategy;
using TradingBot.UnitTests.Analysis;
using System.Reflection;

namespace TradingBot.UnitTests.Strategy;

public sealed class P13DecisionBoundaryTests
{
    [Theory]
    [InlineData(MultiTimeframeRelationship.AlignedBearish, StrategyReasonCode.P13ContextOpposed)]
    [InlineData(MultiTimeframeRelationship.Mixed, StrategyReasonCode.P13ContextConflict)]
    [InlineData(MultiTimeframeRelationship.Neutral, StrategyReasonCode.P13ContextNeutral)]
    [InlineData(MultiTimeframeRelationship.InsufficientData, StrategyReasonCode.P13ContextMissing)]
    public void Evaluate_BuyContextGateProducesConfiguredNoTradeReason(
        MultiTimeframeRelationship relationship,
        StrategyReasonCode expectedReason)
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        fixture = fixture with
        {
            Context = Context(relationship, fixture.DecisionTimestamp),
        };

        var decision = Assert.Single(Evaluate(fixture, P13DecisionEvaluatorTests.Options(80m, 70m)).Decisions);

        Assert.Equal(StrategyDecisionType.NoTrade, decision.Decision);
        Assert.Equal([expectedReason], decision.ReasonCodes);
        Assert.Null(decision.TotalScore);
        Assert.Null(decision.Rank);
        Assert.Collection(
            decision.HardGateResults,
            gate =>
            {
                Assert.Equal(DecisionGateKind.Context, gate.Kind);
                Assert.False(gate.Passed);
            });
    }

    [Fact]
    public void Evaluate_MissingApproachPreservesTypedStatusAndDoesNotCalculateScore()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        fixture = fixture with
        {
            Approaches = ApproachQualityAnalyzer.Analyze(
                fixture.Freshness.SupplyDemand.SourceCandles,
                fixture.Freshness,
                new ApproachQualityOptions(fixture.Freshness.SupplyDemand.Options, 10)),
        };

        var decision = Assert.Single(Evaluate(fixture, P13DecisionEvaluatorTests.Options(80m, 70m)).Decisions);

        Assert.Equal(StrategyDecisionType.NoTrade, decision.Decision);
        Assert.Contains(StrategyReasonCode.P13ApproachMissing, decision.ReasonCodes);
        Assert.Equal(
            ScoringEvidenceStatus.InsufficientHistory,
            decision.Evidence.ApproachMetric.Status);
        Assert.Equal("InsufficientHistory", decision.Evidence.ApproachMetric.UpstreamStatus);
        Assert.Null(decision.TotalScore);
    }

    [Theory]
    [InlineData(MultiTimeframeRelationship.AlignedBullish, StrategyReasonCode.P13ContextOpposed)]
    [InlineData(MultiTimeframeRelationship.Mixed, StrategyReasonCode.P13ContextConflict)]
    [InlineData(MultiTimeframeRelationship.Neutral, StrategyReasonCode.P13ContextNeutral)]
    [InlineData(MultiTimeframeRelationship.InsufficientData, StrategyReasonCode.P13ContextMissing)]
    public void Evaluate_ContextGateUsesApprovedSellPolicy(
        MultiTimeframeRelationship relationship,
        StrategyReasonCode expectedReason)
    {
        var fixture = P13DecisionEvaluatorTests.CreateSellFixture();
        fixture = fixture with
        {
            Context = Context(relationship, fixture.DecisionTimestamp),
        };

        var decision = Assert.Single(P13DecisionEvaluatorTests.Evaluate(
            fixture,
            P13DecisionEvaluatorTests.Options(80m, 70m)).Decisions);

        Assert.Equal(StrategyDecisionType.NoTrade, decision.Decision);
        Assert.Equal([expectedReason], decision.ReasonCodes);
        Assert.Null(decision.TotalScore);
    }

    [Fact]
    public void Evaluate_ThresholdIsInclusiveAndBelowThresholdIsNoTrade()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);

        var equal = Assert.Single(Evaluate(
            fixture,
            P13DecisionEvaluatorTests.Options(70m, 70m)).Decisions);
        var below = Assert.Single(Evaluate(
            fixture,
            P13DecisionEvaluatorTests.Options(69m, 70m)).Decisions);

        Assert.Equal(StrategyDecisionType.Buy, equal.Decision);
        Assert.Equal(StrategyReasonCode.P13Accepted, Assert.Single(equal.ReasonCodes));
        Assert.Equal(StrategyDecisionType.NoTrade, below.Decision);
        Assert.Equal(StrategyReasonCode.P13ScoreBelowThreshold, Assert.Single(below.ReasonCodes));
        Assert.Equal(69m, below.TotalScore);
        Assert.Null(below.Rank);
    }

    [Fact]
    public void Evaluate_NoTriggerAtDecisionTimestampReturnsNoDecision()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var later = fixture.DecisionTimestamp.AddMinutes(15);
        fixture = fixture with { Context = Context(MultiTimeframeRelationship.AlignedBullish, later) };

        var result = StrategyDecisionEvaluator.Evaluate(
            fixture.Setups,
            fixture.Freshness,
            fixture.Reactions,
            fixture.Approaches,
            fixture.Context,
            P13DecisionEvaluatorTests.Options(80m, 70m),
            later);

        Assert.Empty(result.Decisions);
    }

    [Fact]
    public void Evaluate_UnsafeP9P10OrManifestlessP11ProvenanceThrows()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var candles = fixture.Freshness.SupplyDemand.SourceCandles;
        var unsafeReaction = ZoneReactionAnalyzer.Analyze(
            candles,
            new ZoneReactionOptions(fixture.Freshness.SupplyDemand.Options));
        var unsafeApproach = ApproachQualityAnalyzer.Analyze(
            candles,
            new ApproachQualityOptions(fixture.Freshness.SupplyDemand.Options, 3));
        var legacySource = MultiTimeframeContextBuilderTests.CreateSource(
            Timeframe.M15,
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var manifestless = MultiTimeframeContextBuilder.Build(
            [legacySource],
            new MultiTimeframeContextOptions([Timeframe.M15]),
            fixture.DecisionTimestamp);

        Assert.Throws<ArgumentException>(() => StrategyDecisionEvaluator.Evaluate(
            fixture.Setups,
            fixture.Freshness,
            unsafeReaction,
            fixture.Approaches,
            fixture.Context,
            P13DecisionEvaluatorTests.Options(80m, 70m),
            fixture.DecisionTimestamp));
        Assert.Throws<ArgumentException>(() => StrategyDecisionEvaluator.Evaluate(
            fixture.Setups,
            fixture.Freshness,
            fixture.Reactions,
            unsafeApproach,
            fixture.Context,
            P13DecisionEvaluatorTests.Options(80m, 70m),
            fixture.DecisionTimestamp));
        Assert.Throws<ArgumentException>(() => StrategyDecisionEvaluator.Evaluate(
            fixture.Setups,
            fixture.Freshness,
            fixture.Reactions,
            fixture.Approaches,
            manifestless,
            P13DecisionEvaluatorTests.Options(80m, 70m),
            fixture.DecisionTimestamp));
    }

    [Fact]
    public void Evaluate_AlteredP9TouchMetricThrows()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var original = Assert.Single(fixture.Reactions.TouchObservations);
        var altered = original with
        {
            DirectionalWickRange = FeatureValue.FromValue(
                original.DirectionalWickRange.Value!.Value + 1m),
        };

        Assert.Throws<ArgumentException>(() => Evaluate(
            fixture with { Reactions = ReplaceObservation(fixture.Reactions, altered) },
            P13DecisionEvaluatorTests.Options(80m, 70m)));
    }

    [Fact]
    public void Evaluate_InvalidP9TouchStreakOrClassificationThrows()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var original = Assert.Single(fixture.Reactions.TouchObservations);
        var altered = original with
        {
            InsideCloseStreak = 2,
            Classification = ZoneReactionState.Accepted,
        };

        Assert.Throws<ArgumentException>(() => Evaluate(
            fixture with { Reactions = ReplaceObservation(fixture.Reactions, altered) },
            P13DecisionEvaluatorTests.Options(80m, 70m)));
    }

    [Fact]
    public void Evaluate_P9TouchObservationOptionMismatchThrows()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var original = Assert.Single(fixture.Reactions.TouchObservations);
        var altered = original with
        {
            Options = new ZoneReactionOptions(
                original.Options.SupplyDemandOptions,
                original.Options.MinimumRejectionWickRange,
                original.Options.MinimumRejectionCloseLocation,
                original.Options.MinimumRejectionPenetrationFraction,
                original.Options.AcceptanceConsecutiveCloses + 1),
        };

        Assert.Throws<ArgumentException>(() => Evaluate(
            fixture with { Reactions = ReplaceObservation(fixture.Reactions, altered) },
            P13DecisionEvaluatorTests.Options(80m, 70m)));
    }

    [Fact]
    public void Evaluate_TriggerEmbeddedP12OptionsMismatchThrows()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var trigger = fixture.Setups.Events.Single(value => value.Kind == SetupEventKind.Triggered);
        var alteredEvidence = new SetupEvidence(
            trigger.Setup.Zone,
            trigger.Evidence.FreshnessEvent,
            trigger.Evidence.SourceCandle,
            trigger.AvailableAtUtc,
            fixture.Freshness.SupplyDemand,
            new SetupDetectionOptions(Timeframe.M15, fixture.Setups.Options.MaxWatchingBars + 1));

        Assert.Throws<ArgumentException>(() => Evaluate(
            fixture with
            {
                Setups = ReplaceTrigger(
                    fixture.Setups,
                    new SetupLifecycleEvent(trigger.Setup, trigger.Kind, trigger.State, alteredEvidence)),
            },
            P13DecisionEvaluatorTests.Options(80m, 70m)));
    }

    [Fact]
    public void Evaluate_TriggerEmbeddedP3OptionsOrZoneMismatchThrows()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var trigger = fixture.Setups.Events.Single(value => value.Kind == SetupEventKind.Triggered);
        var differentP3 = SupplyDemandZoneAnalyzer.Analyze(
            fixture.Freshness.SupplyDemand.SourceCandles,
            new SupplyDemandOptions(
                fixture.Freshness.SupplyDemand.Options.FeatureOptions,
                maximumBaseCandles: fixture.Freshness.SupplyDemand.Options.MaximumBaseCandles + 1));
        var alteredEvidence = new SetupEvidence(
            P13DecisionEvaluatorTests.CreateSellFixture().Freshness.SupplyDemand.Zones[0],
            trigger.Evidence.FreshnessEvent,
            trigger.Evidence.SourceCandle,
            trigger.AvailableAtUtc,
            differentP3,
            fixture.Setups.Options);

        Assert.Throws<ArgumentException>(() => Evaluate(
            fixture with
            {
                Setups = ReplaceTrigger(
                    fixture.Setups,
                    new SetupLifecycleEvent(trigger.Setup, trigger.Kind, trigger.State, alteredEvidence)),
            },
            P13DecisionEvaluatorTests.Options(80m, 70m)));
    }

    [Fact]
    public void Evaluate_TriggerSetupTimeframeMismatchThrows()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var trigger = fixture.Setups.Events.Single(value => value.Kind == SetupEventKind.Triggered);
        var alteredSetup = new SetupCandidate(
            trigger.Setup.SetupId,
            trigger.Setup.Family,
            trigger.Setup.Direction,
            trigger.Setup.Zone,
            Timeframe.H1,
            trigger.Setup.CreatedAtUtc);

        Assert.Throws<ArgumentException>(() => Evaluate(
            fixture with
            {
                Setups = ReplaceTrigger(
                    fixture.Setups,
                    new SetupLifecycleEvent(
                        alteredSetup,
                        trigger.Kind,
                        trigger.State,
                        trigger.Evidence)),
            },
            P13DecisionEvaluatorTests.Options(80m, 70m)));
    }

    private static StrategyDecisionResult Evaluate(
        P13DecisionEvaluatorTests.P13Fixture fixture,
        DecisionScoringOptions options) => StrategyDecisionEvaluator.Evaluate(
            fixture.Setups,
            fixture.Freshness,
            fixture.Reactions,
            fixture.Approaches,
            fixture.Context,
            options,
            fixture.DecisionTimestamp);

    private static ZoneReactionResult ReplaceObservation(
        ZoneReactionResult source,
        ZoneReactionTouchObservation observation)
    {
        var constructor = typeof(ZoneReactionResult)
            .GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single();
        return (ZoneReactionResult)constructor.Invoke(
        [
            source.Options,
            source.Freshness,
            Array.AsReadOnly(new[] { observation }),
            source.Reactions,
            source.Events,
        ]);
    }

    private static SetupDetectionResult ReplaceTrigger(
        SetupDetectionResult source,
        SetupLifecycleEvent trigger) => new(
            source.Options,
            source.SupplyDemandOptions,
            source.Setups,
            Array.AsReadOnly(source.Events
                .Select(value => value.Kind == SetupEventKind.Triggered ? trigger : value)
                .ToArray()));

    private static MultiTimeframeContextResult Context(
        MultiTimeframeRelationship relationship,
        DateTimeOffset asOfUtc)
    {
        TimeframeContextSource[] sources = relationship switch
        {
            MultiTimeframeRelationship.AlignedBullish =>
            [MultiTimeframeContextBuilderTests.CreateSource(
                Timeframe.M15,
                MultiTimeframeContextBuilderTests.TrendFixture.Bullish)],
            MultiTimeframeRelationship.AlignedBearish =>
            [MultiTimeframeContextBuilderTests.CreateSource(
                Timeframe.M15,
                MultiTimeframeContextBuilderTests.TrendFixture.Bearish)],
            MultiTimeframeRelationship.Mixed =>
            [
                MultiTimeframeContextBuilderTests.CreateSource(
                    Timeframe.M15,
                    MultiTimeframeContextBuilderTests.TrendFixture.Bullish),
                MultiTimeframeContextBuilderTests.CreateSource(
                    Timeframe.H1,
                    MultiTimeframeContextBuilderTests.TrendFixture.Bearish),
            ],
            MultiTimeframeRelationship.Neutral =>
            [MultiTimeframeContextBuilderTests.CreateSource(
                Timeframe.M15,
                MultiTimeframeContextBuilderTests.TrendFixture.Neutral)],
            MultiTimeframeRelationship.InsufficientData =>
            [MultiTimeframeContextBuilderTests.CreateSource(
                Timeframe.H1,
                MultiTimeframeContextBuilderTests.TrendFixture.Bullish)],
            _ => throw new ArgumentOutOfRangeException(nameof(relationship)),
        };
        var configured = relationship is MultiTimeframeRelationship.Mixed or
            MultiTimeframeRelationship.InsufficientData
            ? new MultiTimeframeContextOptions([Timeframe.M15, Timeframe.H1])
            : new MultiTimeframeContextOptions([Timeframe.M15]);
        return MultiTimeframeContextBuilder.Build(
            sources,
            configured,
            asOfUtc,
            new ContextSourceIdentity(
                P13DecisionEvaluatorTests.Instrument,
                new DataProviderId("BINANCE"),
                "V1"));
    }
}
