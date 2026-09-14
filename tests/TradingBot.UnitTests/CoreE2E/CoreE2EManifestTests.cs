using TradingBot.CoreE2E;
using TradingBot.Analysis;
using TradingBot.Domain;
using TradingBot.Strategy;

namespace TradingBot.UnitTests.CoreE2E;

public sealed class CoreE2EManifestTests
{
    [Fact]
    public void Approved_CapturesTheCompleteFrozenResearchBaselineExplicitly()
    {
        var manifest = CoreE2EManifest.Approved;

        Assert.Equal(Guid.Parse("de0166dd-a807-5ac6-bb96-836c156ced3e"), manifest.Dataset.DatasetDefinitionId);
        Assert.Equal("binance-spot-xautusdt-15m-20260601-20260901-v1", manifest.Dataset.DatasetVersion);
        Assert.Equal("XAUTUSDT", manifest.Dataset.Symbol);
        Assert.Equal(Timeframe.M15, manifest.Dataset.Timeframe);
        Assert.Equal(DateTimeOffset.Parse("2026-06-01T00:00:00Z"), manifest.Dataset.FromUtc);
        Assert.Equal(DateTimeOffset.Parse("2026-09-01T00:00:00Z"), manifest.Dataset.ToUtc);
        Assert.Equal(8_832, manifest.Dataset.CandleCount);
        Assert.Equal("SHA-256", manifest.Dataset.HashAlgorithm);
        Assert.Equal("74926f08e8ccdc906c1d23ce5c53c86cea2a99b66468b3b1f4482e5faf1da0bc", manifest.Dataset.ContentHash);

        Assert.Equal("BINANCE", manifest.Instrument.Venue);
        Assert.Equal("XAUTUSDT", manifest.Instrument.Symbol);
        Assert.Equal("XAUT", manifest.Instrument.BaseAsset);
        Assert.Equal("USDT", manifest.Instrument.QuoteAsset);
        Assert.Equal("SPOT", manifest.Instrument.InstrumentType);
        Assert.Equal("BINANCE_PUBLIC_DATA", manifest.Provider.Value);
        Assert.Equal(manifest.Dataset.DatasetVersion, manifest.SourceVersion);
        Assert.Equal([Timeframe.M15, Timeframe.H1, Timeframe.H4], manifest.ContextOptions.Timeframes);

        Assert.Equal(14, manifest.FeatureOptions.AtrPeriod);
        Assert.Equal(100, manifest.FeatureOptions.AtrPercentileLookback);
        Assert.Equal((2, 2), (manifest.SwingOptions.MicroWindow.LeftBars, manifest.SwingOptions.MicroWindow.RightBars));
        Assert.Equal((5, 5), (manifest.SwingOptions.MinorWindow.LeftBars, manifest.SwingOptions.MinorWindow.RightBars));
        Assert.Equal((10, 10), (manifest.SwingOptions.MajorWindow.LeftBars, manifest.SwingOptions.MajorWindow.RightBars));
        Assert.Equal(SwingDegree.Minor, manifest.SwingOptions.StructureDegree);
        Assert.Equal(0m, manifest.SwingOptions.EqualTolerance);
        Assert.Equal(0m, manifest.SwingOptions.BreakTolerance);

        Assert.Same(manifest.FeatureOptions, manifest.SupplyDemandOptions.FeatureOptions);
        Assert.Equal(3, manifest.SupplyDemandOptions.MaximumBaseCandles);
        Assert.Equal(1m, manifest.SupplyDemandOptions.BaseMaxRangeAtr);
        Assert.Equal(0.5m, manifest.SupplyDemandOptions.BaseMaxBodyRange);
        Assert.Equal(0.5m, manifest.SupplyDemandOptions.LegMinBodyAtr);
        Assert.Same(manifest.FeatureOptions, manifest.GapOptions.FeatureOptions);
        Assert.Equal(0m, manifest.GapOptions.MinimumSizeAtr);
        Assert.Same(manifest.SwingOptions, manifest.LiquidityOptions.SwingOptions);
        Assert.Equal(0m, manifest.LiquidityOptions.PenetrationTolerance);
        Assert.True(manifest.LiquidityOptions.IncludePreviousDayLevels);

        Assert.Same(manifest.FeatureOptions, manifest.RegimeOptions.FeatureOptions);
        Assert.Same(manifest.SwingOptions, manifest.RegimeOptions.SwingOptions);
        Assert.Equal(2, manifest.RegimeOptions.TrendConfirmationBars);
        Assert.Equal(0.20m, manifest.RegimeOptions.LowVolatilityEnter);
        Assert.Equal(0.30m, manifest.RegimeOptions.LowVolatilityExit);
        Assert.Equal(0.70m, manifest.RegimeOptions.HighVolatilityExit);
        Assert.Equal(0.80m, manifest.RegimeOptions.HighVolatilityEnter);

        Assert.Same(manifest.FeatureOptions, manifest.SpikeOptions.FeatureOptions);
        Assert.Same(manifest.SwingOptions, manifest.SpikeOptions.SwingOptions);
        Assert.Equal(1.5m, manifest.SpikeOptions.MinimumRangeAtr);
        Assert.Equal(1m, manifest.SpikeOptions.MinimumBodyAtr);
        Assert.Equal(0.60m, manifest.SpikeOptions.MinimumBodyRange);
        Assert.Equal(0.75m, manifest.SpikeOptions.MinimumDirectionalCloseLocation);
        Assert.Equal(3, manifest.SpikeOptions.SpeedLookbackBars);
        Assert.Equal(1m, manifest.SpikeOptions.MinimumSpeedAtr);
        Assert.Equal(3, manifest.SpikeOptions.BreakoutLookbackBars);
        Assert.Equal(2, manifest.SpikeOptions.FollowThroughHorizonBars);
        Assert.Equal(0.5m, manifest.SpikeOptions.MinimumFollowThroughAtr);

        Assert.Same(manifest.SupplyDemandOptions, manifest.ReactionOptions.SupplyDemandOptions);
        Assert.Equal(0.50m, manifest.ReactionOptions.MinimumRejectionWickRange);
        Assert.Equal(0.75m, manifest.ReactionOptions.MinimumRejectionCloseLocation);
        Assert.Equal(0m, manifest.ReactionOptions.MinimumRejectionPenetrationFraction);
        Assert.Equal(2, manifest.ReactionOptions.AcceptanceConsecutiveCloses);
        Assert.Same(manifest.SupplyDemandOptions, manifest.ApproachOptions.SupplyDemandOptions);
        Assert.Equal(3, manifest.ApproachOptions.LookbackBars);

        Assert.Equal(Timeframe.M15, manifest.SetupOptions.Timeframe);
        Assert.Equal(16, manifest.SetupOptions.MaxWatchingBars);
        Assert.Equal(Timeframe.M15, manifest.DecisionOptions.EntryTimeframe);
        Assert.Equal(ZoneMetricSelector.DepartureBodyAtr, manifest.DecisionOptions.ZoneMetric);
        Assert.Equal(ReactionMetricSelector.DirectionalWickRange, manifest.DecisionOptions.ReactionMetric);
        Assert.Equal(ApproachMetricSelector.DirectionalBarFraction, manifest.DecisionOptions.ApproachMetric);
        Assert.Equal(34m, manifest.DecisionOptions.ZoneWeight);
        Assert.Equal(33m, manifest.DecisionOptions.ReactionWeight);
        Assert.Equal(33m, manifest.DecisionOptions.ApproachWeight);
        Assert.Equal(50m, manifest.DecisionOptions.MinimumAcceptanceScore);

        AssertMapping(manifest.DecisionOptions.ZoneMapping, [null, 0m, 1m, 2m], [0m, 1m, 2m, null], [0m, 0m, 50m, 100m], [0m, 50m, 100m, 100m]);
        AssertMapping(manifest.DecisionOptions.ReactionMapping, [null, 0m, 1m], [0m, 1m, null], [0m, 0m, 100m], [0m, 100m, 100m]);
        AssertMapping(manifest.DecisionOptions.ApproachMapping, [null, 0m, 1m], [0m, 1m, null], [0m, 0m, 100m], [0m, 100m, 100m]);

        Assert.Equal(0m, manifest.TradePlanOptions.StopBufferPrice);
        Assert.Equal(2m, manifest.TradePlanOptions.TargetRMultiple);
        Assert.Equal(1.5m, manifest.TradePlanOptions.MinimumGrossRR);
        Assert.Equal(100m, manifest.SizingInput.RiskCapital);
        Assert.Equal(1m, manifest.SizingInput.RiskValuePerPriceUnitPerQuantity);
        Assert.Null(manifest.SizingInput.QuantityStep);
        Assert.Equal("USDT", manifest.AccountRiskCurrency);
        Assert.Equal("XAUT", manifest.QuantityUnit);
        Assert.Equal("USDT_PER_XAUT", manifest.PriceUnit);
        Assert.False(string.IsNullOrWhiteSpace(manifest.CanonicalJson));
        Assert.Matches("^[0-9a-f]{64}$", manifest.ManifestSha256);
    }

    [Fact]
    public void Approved_RecreatedManifestHasStableCanonicalJsonAndHash()
    {
        var first = CoreE2EManifest.CreateApproved();
        var second = CoreE2EManifest.CreateApproved();

        Assert.Equal(first.CanonicalJson, second.CanonicalJson);
        Assert.Equal(first.ManifestSha256, second.ManifestSha256);
    }

    [Fact]
    public void CanonicalManifest_BindsEveryP1ThroughP14DefinitionVersion()
    {
        var json = CoreE2EManifest.Approved.CanonicalJson;

        Assert.Contains(CandleFeatureSeries.CurrentDefinitionVersion, json, StringComparison.Ordinal);
        Assert.Contains(SwingStructureResult.CurrentDefinitionVersion, json, StringComparison.Ordinal);
        Assert.Contains(SupplyDemandResult.CurrentDefinitionVersion, json, StringComparison.Ordinal);
        Assert.Contains(ZoneFreshnessResult.CurrentDefinitionVersion, json, StringComparison.Ordinal);
        Assert.Contains(GapImbalanceResult.CurrentDefinitionVersion, json, StringComparison.Ordinal);
        Assert.Contains(LiquiditySweepResult.CurrentDefinitionVersion, json, StringComparison.Ordinal);
        Assert.Contains(MarketRegimeSeries.CurrentDefinitionVersion, json, StringComparison.Ordinal);
        Assert.Contains(SpikeDisplacementResult.CurrentDefinitionVersion, json, StringComparison.Ordinal);
        Assert.Contains(ZoneReactionResult.CurrentDefinitionVersion, json, StringComparison.Ordinal);
        Assert.Contains(ApproachQualityResult.CurrentDefinitionVersion, json, StringComparison.Ordinal);
        Assert.Contains(MultiTimeframeContextResult.CurrentDefinitionVersion, json, StringComparison.Ordinal);
        Assert.Contains(SetupDetectionResult.CurrentDefinitionVersion, json, StringComparison.Ordinal);
        Assert.Contains(StrategyDecisionResult.CurrentDefinitionVersion, json, StringComparison.Ordinal);
        Assert.Contains(TradePlanEvaluationResult.CurrentDefinitionVersion, json, StringComparison.Ordinal);
    }

    private static void AssertMapping(
        ScoreMapping mapping,
        decimal?[] lowerBounds,
        decimal?[] upperBounds,
        decimal[] lowerScores,
        decimal[] upperScores)
    {
        Assert.Equal(lowerBounds, mapping.Ranges.Select(value => value.LowerBound));
        Assert.Equal(upperBounds, mapping.Ranges.Select(value => value.UpperBound));
        Assert.Equal(lowerScores, mapping.Ranges.Select(value => value.LowerScore));
        Assert.Equal(upperScores, mapping.Ranges.Select(value => value.UpperScore));
        Assert.All(mapping.Ranges, value =>
        {
            Assert.False(value.UpperBound is null && value.IncludesUpperBound);
            Assert.False(value.LowerBound is null && value.IncludesLowerBound);
        });
    }
}
