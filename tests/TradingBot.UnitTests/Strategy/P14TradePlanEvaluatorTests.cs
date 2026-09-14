using TradingBot.Analysis;
using TradingBot.Domain;
using TradingBot.Strategy;
using TradingBot.UnitTests.Analysis;
using System.Globalization;

namespace TradingBot.UnitTests.Strategy;

public sealed class P14TradePlanEvaluatorTests
{
    [Fact]
    public void Evaluate_AcceptedBuyBuildsDecisionCloseDistalFixedRPlan()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var decision = Assert.Single(P13DecisionEvaluatorTests.Evaluate(
            fixture,
            P13DecisionEvaluatorTests.Options(80m, 70m)).Decisions);
        var options = new TradePlanOptions(
            stopBufferPrice: 0m,
            targetRMultiple: 2m,
            minimumGrossRR: 1.5m);
        var sizing = new TradePlanSizingInput(
            riskCapital: 100m,
            riskValuePerPriceUnitPerQuantity: 1m,
            quantityStep: null);

        var result = TradePlanEvaluator.Evaluate(decision, options, sizing);

        Assert.Equal(TradePlanEvaluationState.Planned, result.State);
        Assert.Null(result.Rejection);
        var plan = Assert.IsType<TradePlan>(result.Plan);
        Assert.Same(decision, result.Decision);
        Assert.Same(decision, plan.Decision);
        Assert.Equal(decision.DecisionId, plan.DecisionId);
        Assert.Equal(decision.SetupId, plan.SetupId);
        Assert.Equal(SetupDirection.Buy, plan.Direction);
        Assert.Equal(decision.DecisionTimestamp, plan.PlanTimestamp);
        Assert.Equal(TradeEntryModel.DecisionClose, plan.EntryModel);
        Assert.Equal(8m, plan.EntryPrice);
        Assert.Equal(TradeStopModel.ZoneDistalWithAbsoluteBuffer, plan.StopModel);
        Assert.Equal(6m, plan.ZoneDistalPrice);
        Assert.Equal(0m, plan.StopBufferPrice);
        Assert.Equal(6m, plan.StopPrice);
        Assert.Equal(2m, plan.RiskDistance);
        Assert.Equal(TradeTargetModel.FixedR, plan.TargetModel);
        Assert.Equal(2m, plan.TargetRMultiple);
        Assert.Equal(12m, plan.TargetPrice);
        Assert.Equal(4m, plan.RewardDistance);
        Assert.Equal(2m, plan.GrossRR);
        Assert.Equal(1.5m, plan.MinimumGrossRR);
        Assert.Equal(100m, plan.RiskCapital);
        Assert.Equal(1m, plan.RiskValuePerPriceUnitPerQuantity);
        Assert.Equal(2m, plan.PerUnitRisk);
        Assert.Equal(50m, plan.RawQuantity);
        Assert.Null(plan.QuantityStep);
        Assert.Equal(50m, plan.Quantity);
        Assert.Equal(decision.Rank, plan.P13Rank);
        Assert.Equal("P14.TRADE_PLAN.V1", plan.DefinitionVersion);
        Assert.Equal(64, plan.PlanId.Value.Length);
        Assert.Equal(options.ConfigurationFingerprint, plan.ConfigurationFingerprint);
        Assert.Equal(sizing.InputFingerprint, plan.SizingInputFingerprint);
    }

    [Fact]
    public void Evaluate_AcceptedSellBuildsDirectionallyCorrectPlan()
    {
        var fixture = P13DecisionEvaluatorTests.CreateSellFixture();
        var decision = Assert.Single(P13DecisionEvaluatorTests.Evaluate(
            fixture,
            P13DecisionEvaluatorTests.Options(80m, 70m)).Decisions);

        var result = TradePlanEvaluator.Evaluate(
            decision,
            new TradePlanOptions(0m, 2m, 2m),
            new TradePlanSizingInput(100m, 1m, null));

        var plan = Assert.IsType<TradePlan>(result.Plan);
        Assert.Equal(SetupDirection.Sell, plan.Direction);
        Assert.Equal(7m, plan.EntryPrice);
        Assert.Equal(10m, plan.ZoneDistalPrice);
        Assert.Equal(10m, plan.StopPrice);
        Assert.Equal(3m, plan.RiskDistance);
        Assert.Equal(1m, plan.TargetPrice);
        Assert.Equal(6m, plan.RewardDistance);
        Assert.Equal(2m, plan.GrossRR);
        Assert.Equal(100m / 3m, plan.RawQuantity);
        Assert.Equal(plan.RawQuantity, plan.Quantity);
    }

    [Fact]
    public void Evaluate_P13NoTradeReturnsIneligibleWithoutPlanOrRejection()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var decision = Assert.Single(P13DecisionEvaluatorTests.Evaluate(
            fixture,
            P13DecisionEvaluatorTests.Options(80m, 90m)).Decisions);
        Assert.Equal(StrategyDecisionType.NoTrade, decision.Decision);

        var result = TradePlanEvaluator.Evaluate(
            decision,
            new TradePlanOptions(0m, 2m, 1m),
            new TradePlanSizingInput(100m, 1m, null));

        Assert.Equal(TradePlanEvaluationState.Ineligible, result.State);
        Assert.Same(decision, result.Decision);
        Assert.Null(result.Plan);
        Assert.Null(result.Rejection);
    }

    [Fact]
    public void Evaluate_NoncanonicalDecisionIdThrowsBeforePlanning()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var decision = Assert.Single(P13DecisionEvaluatorTests.Evaluate(
            fixture,
            P13DecisionEvaluatorTests.Options(80m, 70m)).Decisions);
        var altered = CopyDecision(
            decision,
            decisionId: new DecisionId(new string('0', 64)));

        Assert.Throws<ArgumentException>(() => TradePlanEvaluator.Evaluate(
            altered,
            new TradePlanOptions(0m, 2m, 1m),
            new TradePlanSizingInput(100m, 1m, null)));
    }

    [Fact]
    public void Evaluate_DirectionContradictingP12SetupThrowsBeforePlanning()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var decision = Assert.Single(P13DecisionEvaluatorTests.Evaluate(
            fixture,
            P13DecisionEvaluatorTests.Options(80m, 70m)).Decisions);
        var altered = CopyDecision(decision, direction: SetupDirection.Sell);

        Assert.Throws<ArgumentException>(() => TradePlanEvaluator.Evaluate(
            altered,
            new TradePlanOptions(0m, 2m, 1m),
            new TradePlanSizingInput(100m, 1m, null)));
    }

    [Fact]
    public void Evaluate_CanonicalIdWithTimestampBeforeFirstTouchThrows()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var decision = Assert.Single(P13DecisionEvaluatorTests.Evaluate(
            fixture,
            P13DecisionEvaluatorTests.Options(80m, 70m)).Decisions);
        var timestamp = decision.DecisionTimestamp.AddMinutes(-15);
        var altered = CopyDecision(decision, timestamp: timestamp);
        altered = CopyDecision(
            altered,
            decisionId: CanonicalDecisionIdentity.DecisionId(
                altered.SetupId,
                timestamp,
                altered.ConfigurationFingerprint,
                altered.Evidence));

        Assert.Throws<ArgumentException>(() => TradePlanEvaluator.Evaluate(
            altered,
            new TradePlanOptions(0m, 2m, 1m),
            new TradePlanSizingInput(100m, 1m, null)));
    }

    [Fact]
    public void Evaluate_CanonicalIdWithSetupIdContradictingP12Throws()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var decision = Assert.Single(P13DecisionEvaluatorTests.Evaluate(
            fixture,
            P13DecisionEvaluatorTests.Options(80m, 70m)).Decisions);
        var altered = CopyDecision(decision, setupId: new SetupId(new string('a', 64)));
        altered = CopyDecision(
            altered,
            decisionId: CanonicalDecisionIdentity.DecisionId(
                altered.SetupId,
                altered.DecisionTimestamp,
                altered.ConfigurationFingerprint,
                altered.Evidence));

        Assert.Throws<ArgumentException>(() => TradePlanEvaluator.Evaluate(
            altered,
            new TradePlanOptions(0m, 2m, 1m),
            new TradePlanSizingInput(100m, 1m, null)));
    }

    [Fact]
    public void Evaluate_SourceCoordinatesContradictingTriggerCandleThrow()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var decision = Assert.Single(P13DecisionEvaluatorTests.Evaluate(
            fixture,
            P13DecisionEvaluatorTests.Options(80m, 70m)).Decisions);
        StrategyDecision[] altered =
        [
            CopyDecision(
                decision,
                instrument: new Instrument("BINANCE", "ETHUSDT", "ETH", "USDT", "SPOT")),
            CopyDecision(decision, provider: new DataProviderId("KRAKEN")),
            CopyDecision(decision, sourceVersion: "V2"),
            CopyDecision(decision, timeframe: Timeframe.H1),
        ];

        Assert.All(altered, value => Assert.Throws<ArgumentException>(() =>
            TradePlanEvaluator.Evaluate(
                value,
                new TradePlanOptions(0m, 2m, 1m),
                new TradePlanSizingInput(100m, 1m, null))));
    }

    [Fact]
    public void Evaluate_EmbeddedP12ZoneContradictingSetupAndTouchThrows()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var decision = Assert.Single(P13DecisionEvaluatorTests.Evaluate(
            fixture,
            P13DecisionEvaluatorTests.Options(80m, 70m)).Decisions);
        var trigger = decision.Evidence.Trigger;
        var otherZone = P13DecisionEvaluatorTests.CreateSellFixture()
            .Freshness.SupplyDemand.Zones[0];
        var alteredSetupEvidence = new SetupEvidence(
            otherZone,
            trigger.Evidence.FreshnessEvent,
            trigger.Evidence.SourceCandle,
            trigger.Evidence.AvailableAtUtc,
            fixture.Freshness.SupplyDemand,
            trigger.Evidence.SetupDetectionOptions);
        var alteredTrigger = new SetupLifecycleEvent(
            trigger.Setup,
            trigger.Kind,
            trigger.State,
            alteredSetupEvidence);
        var alteredEvidence = CopyEvidence(decision.Evidence, alteredTrigger);
        var altered = CopyDecision(decision, evidence: alteredEvidence);
        altered = CopyDecision(
            altered,
            decisionId: CanonicalDecisionIdentity.DecisionId(
                altered.SetupId,
                altered.DecisionTimestamp,
                altered.ConfigurationFingerprint,
                altered.Evidence));

        Assert.Throws<ArgumentException>(() => TradePlanEvaluator.Evaluate(
            altered,
            new TradePlanOptions(0m, 2m, 1m),
            new TradePlanSizingInput(100m, 1m, null)));
    }

    [Fact]
    public void Evaluate_StopEqualToEntryReturnsInvalidRiskGeometryRejection()
    {
        var candles = P13DecisionEvaluatorTests.CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 11m, 12m),
            (12m, 13m, 10m, 11m),
            (11m, 12m, 9m, 10m),
            (10m, 11m, 6m, 6m));
        var fixture = P13DecisionEvaluatorTests.CreateFixtureFromCandles(candles);
        var decision = Assert.Single(P13DecisionEvaluatorTests.Evaluate(
            fixture,
            P13DecisionEvaluatorTests.Options(80m, 70m)).Decisions);

        var result = TradePlanEvaluator.Evaluate(
            decision,
            new TradePlanOptions(0m, 2m, 1m),
            new TradePlanSizingInput(100m, 1m, null));

        Assert.Equal(TradePlanEvaluationState.Rejected, result.State);
        Assert.Null(result.Plan);
        Assert.Equal(
            TradePlanRejectionReason.P14InvalidRiskGeometry,
            Assert.IsType<TradePlanRejection>(result.Rejection).Reason);
    }

    [Theory]
    [InlineData(-0.01, 2, 1)]
    [InlineData(0, 0, 1)]
    [InlineData(0, -1, 1)]
    [InlineData(0, 2, 0)]
    [InlineData(0, 2, -1)]
    public void TradePlanOptions_InvalidValuesThrow(
        decimal stopBuffer,
        decimal targetR,
        decimal minimumRR)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new TradePlanOptions(stopBuffer, targetR, minimumRR));
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(-1, 1, 1)]
    [InlineData(1, 0, 1)]
    [InlineData(1, -1, 1)]
    [InlineData(1, 1, 0)]
    [InlineData(1, 1, -1)]
    public void TradePlanSizingInput_InvalidValuesThrow(
        decimal riskCapital,
        decimal valuationFactor,
        decimal quantityStep)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new TradePlanSizingInput(riskCapital, valuationFactor, quantityStep));
    }

    [Fact]
    public void Evaluate_GrossRrBelowMinimumReturnsAuditableRejection()
    {
        var decision = CreateBuyDecision();
        var options = new TradePlanOptions(0m, 1.99m, 2m);
        var sizing = new TradePlanSizingInput(100m, 1m, null);

        var result = TradePlanEvaluator.Evaluate(decision, options, sizing);

        Assert.Equal(TradePlanEvaluationState.Rejected, result.State);
        Assert.Null(result.Plan);
        var rejection = Assert.IsType<TradePlanRejection>(result.Rejection);
        Assert.Same(decision, rejection.Decision);
        Assert.Equal(TradePlanRejectionReason.P14RrTooLow, rejection.Reason);
        Assert.Equal(8m, rejection.EntryPrice);
        Assert.Equal(6m, rejection.ZoneDistalPrice);
        Assert.Equal(6m, rejection.StopPrice);
        Assert.Equal(2m, rejection.RiskDistance);
        Assert.Equal(11.98m, rejection.TargetPrice);
        Assert.Equal(3.98m, rejection.RewardDistance);
        Assert.Equal(1.99m, rejection.GrossRR);
        Assert.Null(rejection.PerUnitRisk);
        Assert.Null(rejection.RawQuantity);
        Assert.Null(rejection.Quantity);
        Assert.Equal(options.ConfigurationFingerprint, rejection.ConfigurationFingerprint);
        Assert.Equal(sizing.InputFingerprint, rejection.SizingInputFingerprint);
        Assert.Equal(64, rejection.EffectiveFingerprint.Length);
    }

    [Theory]
    [InlineData(10, 10)]
    [InlineData(6, 6)]
    [InlineData(1000, 0)]
    public void Evaluate_QuantityStepRoundsDownExactlyOrRejectsZero(
        decimal quantityStep,
        decimal expectedQuantity)
    {
        var decision = CreateBuyDecision();

        var result = TradePlanEvaluator.Evaluate(
            decision,
            new TradePlanOptions(0m, 2m, 2m),
            new TradePlanSizingInput(20m, 1m, quantityStep));

        if (expectedQuantity == 0m)
        {
            Assert.Equal(TradePlanEvaluationState.Rejected, result.State);
            var rejection = Assert.IsType<TradePlanRejection>(result.Rejection);
            Assert.Equal(TradePlanRejectionReason.P14QuantityZero, rejection.Reason);
            Assert.Equal(2m, rejection.PerUnitRisk);
            Assert.Equal(10m, rejection.RawQuantity);
            Assert.Equal(0m, rejection.Quantity);
            return;
        }

        var plan = Assert.IsType<TradePlan>(result.Plan);
        Assert.Equal(10m, plan.RawQuantity);
        Assert.Equal(expectedQuantity, plan.Quantity);
        Assert.True(plan.Quantity <= plan.RawQuantity);
    }

    [Fact]
    public void Evaluate_NonzeroStopBufferAppliesOutsideZoneForBothDirections()
    {
        var buy = Assert.IsType<TradePlan>(TradePlanEvaluator.Evaluate(
            CreateBuyDecision(),
            new TradePlanOptions(0.5m, 2m, 2m),
            new TradePlanSizingInput(100m, 1m, null)).Plan);
        var sell = Assert.IsType<TradePlan>(TradePlanEvaluator.Evaluate(
            CreateSellDecision(),
            new TradePlanOptions(0.5m, 2m, 2m),
            new TradePlanSizingInput(100m, 1m, null)).Plan);

        Assert.Equal(5.5m, buy.StopPrice);
        Assert.Equal(2.5m, buy.RiskDistance);
        Assert.Equal(13m, buy.TargetPrice);
        Assert.Equal(10.5m, sell.StopPrice);
        Assert.Equal(3.5m, sell.RiskDistance);
        Assert.Equal(0m, sell.TargetPrice);
    }

    [Fact]
    public void Evaluate_ReplayDecimalScaleAndCultureProduceStableIdentity()
    {
        var decision = CreateBuyDecision();
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fa-IR");
            var first = Assert.IsType<TradePlan>(TradePlanEvaluator.Evaluate(
                decision,
                new TradePlanOptions(0.00m, 2.0m, 1.50m),
                new TradePlanSizingInput(100.00m, 1.0m, 0.10m)).Plan);

            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            var second = Assert.IsType<TradePlan>(TradePlanEvaluator.Evaluate(
                decision,
                new TradePlanOptions(0m, 2m, 1.5m),
                new TradePlanSizingInput(100m, 1m, 0.1m)).Plan);

            Assert.Equal(first.ConfigurationFingerprint, second.ConfigurationFingerprint);
            Assert.Equal(first.SizingInputFingerprint, second.SizingInputFingerprint);
            Assert.Equal(first.EffectiveFingerprint, second.EffectiveFingerprint);
            Assert.Equal(first.PlanId, second.PlanId);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public void Evaluate_MaterialSizingChangesAffectPlanIdentity()
    {
        var decision = CreateBuyDecision();
        var options = new TradePlanOptions(0m, 2m, 1m);
        var baseline = Assert.IsType<TradePlan>(TradePlanEvaluator.Evaluate(
            decision,
            options,
            new TradePlanSizingInput(100m, 1m, null)).Plan);
        TradePlan[] changed =
        [
            Assert.IsType<TradePlan>(TradePlanEvaluator.Evaluate(
                decision, options, new TradePlanSizingInput(101m, 1m, null)).Plan),
            Assert.IsType<TradePlan>(TradePlanEvaluator.Evaluate(
                decision, options, new TradePlanSizingInput(100m, 2m, null)).Plan),
            Assert.IsType<TradePlan>(TradePlanEvaluator.Evaluate(
                decision, options, new TradePlanSizingInput(100m, 1m, 0.1m)).Plan),
        ];

        Assert.All(changed, plan => Assert.NotEqual(baseline.PlanId, plan.PlanId));
    }

    [Fact]
    public void Evaluate_CheckedTargetOverflowThrows()
    {
        var decision = CreateBuyDecision();

        Assert.Throws<OverflowException>(() => TradePlanEvaluator.Evaluate(
            decision,
            new TradePlanOptions(0m, decimal.MaxValue, 1m),
            new TradePlanSizingInput(100m, 1m, null)));
    }

    [Fact]
    public void Evaluate_FixedCanonicalVectorsRemainStable()
    {
        var plan = Assert.IsType<TradePlan>(TradePlanEvaluator.Evaluate(
            CreateBuyDecision(),
            new TradePlanOptions(0m, 2m, 1.5m),
            new TradePlanSizingInput(100m, 1m, 0.1m)).Plan);

        Assert.Equal(
            "5d9930bd8bb782d3cd57a970b4dc1644d0940e925fcfed4b2f6557473d95eb69",
            plan.ConfigurationFingerprint);
        Assert.Equal(
            "b53231cbfa938301da174f8886e2d24e7bd966320b801a034fa5fa13150d9fd6",
            plan.SizingInputFingerprint);
        Assert.Equal(
            "a07f8b9ee0e47691152cd1319901c003d21888deed2a6912e250488065663b34",
            plan.EffectiveFingerprint);
        Assert.Equal(
            "67df71395f257ecbd06cc96bf521d95d6cd177470efe712a7469a13c49444b96",
            plan.PlanId.Value);
    }

    [Fact]
    public void Evaluate_NullInputsThrow()
    {
        var decision = CreateBuyDecision();
        var options = new TradePlanOptions(0m, 2m, 1m);
        var sizing = new TradePlanSizingInput(100m, 1m, null);

        Assert.Throws<ArgumentNullException>(() =>
            TradePlanEvaluator.Evaluate(null!, options, sizing));
        Assert.Throws<ArgumentNullException>(() =>
            TradePlanEvaluator.Evaluate(decision, null!, sizing));
        Assert.Throws<ArgumentNullException>(() =>
            TradePlanEvaluator.Evaluate(decision, options, null!));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789")]
    [InlineData("gggggggggggggggggggggggggggggggggggggggggggggggggggggggggggggggg")]
    public void PlanId_InvalidValuesThrow(string value)
    {
        Assert.Throws<ArgumentException>(() => new PlanId(value));
    }

    [Fact]
    public void PlanId_NullThrows()
    {
        Assert.Throws<ArgumentNullException>(() => new PlanId(null!));
    }

    [Fact]
    public void Evaluate_InvalidDecisionOrDirectionEnumThrows()
    {
        var decision = CreateBuyDecision();
        var invalidDecision = CopyDecision(
            decision,
            decisionType: (StrategyDecisionType)int.MaxValue);
        var invalidDirection = CopyDecision(
            decision,
            direction: (SetupDirection)int.MaxValue);
        var options = new TradePlanOptions(0m, 2m, 1m);
        var sizing = new TradePlanSizingInput(100m, 1m, null);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            TradePlanEvaluator.Evaluate(invalidDecision, options, sizing));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            TradePlanEvaluator.Evaluate(invalidDirection, options, sizing));
    }

    [Fact]
    public void Evaluate_NonUtcOrTimestampAfterFirstTouchThrows()
    {
        var decision = CreateBuyDecision();
        var nonUtcTimestamp = decision.DecisionTimestamp.ToOffset(TimeSpan.FromHours(3.5));
        var nonUtc = CopyDecision(decision, timestamp: nonUtcTimestamp);
        nonUtc = CopyDecision(
            nonUtc,
            decisionId: CanonicalDecisionIdentity.DecisionId(
                nonUtc.SetupId,
                nonUtcTimestamp,
                nonUtc.ConfigurationFingerprint,
                nonUtc.Evidence));

        var futureTimestamp = decision.DecisionTimestamp.AddMinutes(15);
        var future = CopyDecision(decision, timestamp: futureTimestamp);
        future = CopyDecision(
            future,
            decisionId: CanonicalDecisionIdentity.DecisionId(
                future.SetupId,
                futureTimestamp,
                future.ConfigurationFingerprint,
                future.Evidence));
        var options = new TradePlanOptions(0m, 2m, 1m);
        var sizing = new TradePlanSizingInput(100m, 1m, null);

        Assert.Throws<ArgumentException>(() =>
            TradePlanEvaluator.Evaluate(nonUtc, options, sizing));
        Assert.Throws<ArgumentException>(() =>
            TradePlanEvaluator.Evaluate(future, options, sizing));
    }

    [Fact]
    public void Evaluate_ValueEqualButNoncanonicalTriggerCandleThrows()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        var decision = Assert.Single(P13DecisionEvaluatorTests.Evaluate(
            fixture,
            P13DecisionEvaluatorTests.Options(80m, 70m)).Decisions);
        var trigger = decision.Evidence.Trigger;
        var clonedCandle = trigger.Evidence.SourceCandle with { };
        Assert.Equal(trigger.Evidence.SourceCandle, clonedCandle);
        Assert.NotSame(trigger.Evidence.SourceCandle, clonedCandle);
        var alteredSetupEvidence = new SetupEvidence(
            trigger.Evidence.Zone,
            trigger.Evidence.FreshnessEvent,
            clonedCandle,
            trigger.Evidence.AvailableAtUtc,
            fixture.Freshness.SupplyDemand,
            trigger.Evidence.SetupDetectionOptions);
        var alteredTrigger = new SetupLifecycleEvent(
            trigger.Setup,
            trigger.Kind,
            trigger.State,
            alteredSetupEvidence);
        var alteredEvidence = CopyEvidence(decision.Evidence, alteredTrigger);
        var altered = CopyDecision(decision, evidence: alteredEvidence);
        altered = CopyDecision(
            altered,
            decisionId: CanonicalDecisionIdentity.DecisionId(
                altered.SetupId,
                altered.DecisionTimestamp,
                altered.ConfigurationFingerprint,
                altered.Evidence));

        Assert.Throws<ArgumentException>(() => TradePlanEvaluator.Evaluate(
            altered,
            new TradePlanOptions(0m, 2m, 1m),
            new TradePlanSizingInput(100m, 1m, null)));
    }

    [Fact]
    public void Evaluate_FutureCandleAppendCannotAlterHistoricalPlan()
    {
        var prefixCandles = P13DecisionEvaluatorTests.CreateCandles(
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
        var prefix = P13DecisionEvaluatorTests.CreateFixtureFromCandles(prefixCandles);
        var full = P13DecisionEvaluatorTests.CreateFixtureFromCandles(
            prefixCandles.Concat(continuation).ToArray());
        var decisionOptions = P13DecisionEvaluatorTests.Options(80m, 70m);
        var prefixDecision = Assert.Single(
            P13DecisionEvaluatorTests.Evaluate(prefix, decisionOptions).Decisions);
        var fullDecision = Assert.Single(
            P13DecisionEvaluatorTests.Evaluate(full, decisionOptions).Decisions);
        var planOptions = new TradePlanOptions(0m, 2m, 1m);
        var sizing = new TradePlanSizingInput(100m, 1m, 0.1m);

        var prefixPlan = Assert.IsType<TradePlan>(
            TradePlanEvaluator.Evaluate(prefixDecision, planOptions, sizing).Plan);
        var fullPlan = Assert.IsType<TradePlan>(
            TradePlanEvaluator.Evaluate(fullDecision, planOptions, sizing).Plan);

        Assert.Equal(prefixDecision.DecisionId, fullDecision.DecisionId);
        Assert.Equal(prefixPlan.PlanId, fullPlan.PlanId);
        Assert.Equal(prefixPlan.EntryPrice, fullPlan.EntryPrice);
        Assert.Equal(prefixPlan.StopPrice, fullPlan.StopPrice);
        Assert.Equal(prefixPlan.TargetPrice, fullPlan.TargetPrice);
        Assert.Equal(prefixPlan.Quantity, fullPlan.Quantity);
    }

    [Fact]
    public void Evaluate_ExplicitValuationFactorControlsPerUnitRiskAndQuantity()
    {
        var plan = Assert.IsType<TradePlan>(TradePlanEvaluator.Evaluate(
            CreateBuyDecision(),
            new TradePlanOptions(0m, 2m, 1m),
            new TradePlanSizingInput(100m, 2m, null)).Plan);

        Assert.Equal(2m, plan.RiskValuePerPriceUnitPerQuantity);
        Assert.Equal(4m, plan.PerUnitRisk);
        Assert.Equal(25m, plan.RawQuantity);
        Assert.Equal(25m, plan.Quantity);
    }

    [Fact]
    public void Evaluate_ReplayAndRankDoNotChangePlanIdentity()
    {
        var decision = CreateBuyDecision();
        var reranked = CopyDecision(decision, rank: 42);
        var options = new TradePlanOptions(0m, 2m, 1m);
        var sizing = new TradePlanSizingInput(100m, 1m, 0.1m);

        var first = Assert.IsType<TradePlan>(
            TradePlanEvaluator.Evaluate(decision, options, sizing).Plan);
        var replay = Assert.IsType<TradePlan>(
            TradePlanEvaluator.Evaluate(decision, options, sizing).Plan);
        var differentRank = Assert.IsType<TradePlan>(
            TradePlanEvaluator.Evaluate(reranked, options, sizing).Plan);

        Assert.Equal(first.PlanId, replay.PlanId);
        Assert.Equal(first.PlanId, differentRank.PlanId);
        Assert.Equal(42, differentRank.P13Rank);
    }

    [Fact]
    public void Evaluate_MaterialConfigurationChangesAffectIdentity()
    {
        var decision = CreateBuyDecision();
        var sizing = new TradePlanSizingInput(100m, 1m, null);
        var baseline = Assert.IsType<TradePlan>(TradePlanEvaluator.Evaluate(
            decision,
            new TradePlanOptions(0m, 2m, 1m),
            sizing).Plan);
        TradePlan[] changed =
        [
            Assert.IsType<TradePlan>(TradePlanEvaluator.Evaluate(
                decision, new TradePlanOptions(0.5m, 2m, 1m), sizing).Plan),
            Assert.IsType<TradePlan>(TradePlanEvaluator.Evaluate(
                decision, new TradePlanOptions(0m, 2.5m, 1m), sizing).Plan),
            Assert.IsType<TradePlan>(TradePlanEvaluator.Evaluate(
                decision, new TradePlanOptions(0m, 2m, 1.5m), sizing).Plan),
        ];

        Assert.All(changed, plan =>
        {
            Assert.NotEqual(baseline.ConfigurationFingerprint, plan.ConfigurationFingerprint);
            Assert.NotEqual(baseline.PlanId, plan.PlanId);
        });
    }

    [Fact]
    public void EvaluationResult_RejectsContradictoryCardinality()
    {
        var decision = CreateBuyDecision();
        var result = TradePlanEvaluator.Evaluate(
            decision,
            new TradePlanOptions(0m, 2m, 1m),
            new TradePlanSizingInput(100m, 1m, null));
        var plan = Assert.IsType<TradePlan>(result.Plan);

        Assert.Throws<ArgumentException>(() => new TradePlanEvaluationResult(
            decision,
            TradePlanEvaluationState.Ineligible,
            plan,
            null));
        Assert.Throws<ArgumentException>(() => new TradePlanEvaluationResult(
            decision,
            TradePlanEvaluationState.Planned,
            null,
            null));
        Assert.Throws<ArgumentException>(() => new TradePlanEvaluationResult(
            decision,
            TradePlanEvaluationState.Rejected,
            plan,
            null));
        Assert.Throws<ArgumentException>(() => new TradePlanEvaluationResult(
            decision,
            (TradePlanEvaluationState)int.MaxValue,
            null,
            null));
    }

    private static StrategyDecision CreateBuyDecision()
    {
        var fixture = P13DecisionEvaluatorTests.CreateFixture(
            MultiTimeframeContextBuilderTests.TrendFixture.Bullish);
        return Assert.Single(P13DecisionEvaluatorTests.Evaluate(
            fixture,
            P13DecisionEvaluatorTests.Options(80m, 70m)).Decisions);
    }

    private static StrategyDecision CreateSellDecision()
    {
        var fixture = P13DecisionEvaluatorTests.CreateSellFixture();
        return Assert.Single(P13DecisionEvaluatorTests.Evaluate(
            fixture,
            P13DecisionEvaluatorTests.Options(80m, 70m)).Decisions);
    }

    private static StrategyDecision CopyDecision(
        StrategyDecision source,
        DecisionId? decisionId = null,
        SetupId? setupId = null,
        SetupDirection? direction = null,
        DateTimeOffset? timestamp = null,
        Instrument? instrument = null,
        DataProviderId? provider = null,
        string? sourceVersion = null,
        Timeframe? timeframe = null,
        DecisionAuditEvidence? evidence = null,
        StrategyDecisionType? decisionType = null,
        int? rank = null) => new(
            decisionId ?? source.DecisionId,
            setupId ?? source.SetupId,
            direction ?? source.SetupDirection,
            instrument ?? source.Instrument,
            provider ?? source.Provider,
            sourceVersion ?? source.SourceVersion,
            timeframe ?? source.EntryTimeframe,
            timestamp ?? source.DecisionTimestamp,
            decisionType ?? source.Decision,
            source.HardGateResults,
            source.ZoneScore,
            source.ReactionScore,
            source.ApproachScore,
            source.TotalScore,
            source.MinimumAcceptanceScore,
            source.ReasonCodes,
            rank ?? source.Rank,
            evidence ?? source.Evidence,
            source.Options);

    private static DecisionAuditEvidence CopyEvidence(
        DecisionAuditEvidence source,
        SetupLifecycleEvent trigger) => new(
            trigger,
            source.Reaction,
            source.Approach,
            source.Context,
            source.ZoneMetric,
            source.ReactionMetric,
            source.ApproachMetric,
            source.ReactionOptions,
            source.ApproachOptions,
            source.SupplyDemandOptions,
            source.Options);

    private static Candle[] CreateCandlesAt(
        DateTimeOffset start,
        params (decimal Open, decimal High, decimal Low, decimal Close)[] values) =>
        values.Select((value, index) =>
        {
            var openTime = start.AddMinutes(index * 15);
            return new Candle(
                P13DecisionEvaluatorTests.Instrument,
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
