using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TradingBot.Analysis;
using TradingBot.Domain;
using TradingBot.Strategy;

namespace TradingBot.CoreE2E;

public sealed record ApprovedDatasetIdentity(
    Guid DatasetDefinitionId,
    string DatasetVersion,
    string Symbol,
    Timeframe Timeframe,
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    long CandleCount,
    string HashAlgorithm,
    string ContentHash);

public sealed class CoreE2EManifest
{
    private const string ManifestVersion = "CORE_E2E_MANIFEST.V1";

    private CoreE2EManifest(
        ApprovedDatasetIdentity dataset,
        Instrument instrument,
        DataProviderId provider,
        string sourceVersion,
        CandleFeatureOptions featureOptions,
        SwingStructureOptions swingOptions,
        SupplyDemandOptions supplyDemandOptions,
        GapImbalanceOptions gapOptions,
        LiquiditySweepOptions liquidityOptions,
        MarketRegimeOptions regimeOptions,
        SpikeDisplacementOptions spikeOptions,
        ZoneReactionOptions reactionOptions,
        ApproachQualityOptions approachOptions,
        MultiTimeframeContextOptions contextOptions,
        SetupDetectionOptions setupOptions,
        DecisionScoringOptions decisionOptions,
        TradePlanOptions tradePlanOptions,
        TradePlanSizingInput sizingInput)
    {
        Dataset = dataset;
        Instrument = instrument;
        Provider = provider;
        SourceVersion = sourceVersion;
        FeatureOptions = featureOptions;
        SwingOptions = swingOptions;
        SupplyDemandOptions = supplyDemandOptions;
        GapOptions = gapOptions;
        LiquidityOptions = liquidityOptions;
        RegimeOptions = regimeOptions;
        SpikeOptions = spikeOptions;
        ReactionOptions = reactionOptions;
        ApproachOptions = approachOptions;
        ContextOptions = contextOptions;
        SetupOptions = setupOptions;
        DecisionOptions = decisionOptions;
        TradePlanOptions = tradePlanOptions;
        SizingInput = sizingInput;
        CanonicalJson = BuildCanonicalJson();
        ManifestSha256 = Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes(CanonicalJson)));
    }

    public static CoreE2EManifest Approved { get; } = CreateApproved();

    public ApprovedDatasetIdentity Dataset { get; }

    public Instrument Instrument { get; }

    public DataProviderId Provider { get; }

    public string SourceVersion { get; }

    public CandleFeatureOptions FeatureOptions { get; }

    public SwingStructureOptions SwingOptions { get; }

    public SupplyDemandOptions SupplyDemandOptions { get; }

    public GapImbalanceOptions GapOptions { get; }

    public LiquiditySweepOptions LiquidityOptions { get; }

    public MarketRegimeOptions RegimeOptions { get; }

    public SpikeDisplacementOptions SpikeOptions { get; }

    public ZoneReactionOptions ReactionOptions { get; }

    public ApproachQualityOptions ApproachOptions { get; }

    public MultiTimeframeContextOptions ContextOptions { get; }

    public SetupDetectionOptions SetupOptions { get; }

    public DecisionScoringOptions DecisionOptions { get; }

    public TradePlanOptions TradePlanOptions { get; }

    public TradePlanSizingInput SizingInput { get; }

    public string AccountRiskCurrency => "USDT";

    public string QuantityUnit => "XAUT";

    public string PriceUnit => "USDT_PER_XAUT";

    public string CanonicalJson { get; }

    public string ManifestSha256 { get; }

    public static CoreE2EManifest CreateApproved()
    {
        var feature = new CandleFeatureOptions(14, 100);
        var swing = new SwingStructureOptions(
            new SwingWindow(2, 2),
            new SwingWindow(5, 5),
            new SwingWindow(10, 10),
            SwingDegree.Minor,
            0m,
            0m);
        var supplyDemand = new SupplyDemandOptions(feature, 3, 1m, 0.5m, 0.5m);
        var gap = new GapImbalanceOptions(feature, 0m);
        var liquidity = new LiquiditySweepOptions(swing, 0m, true);
        var regime = new MarketRegimeOptions(
            swing,
            feature,
            2,
            0.20m,
            0.30m,
            0.70m,
            0.80m);
        var spike = new SpikeDisplacementOptions(
            feature,
            swing,
            1.5m,
            1m,
            0.60m,
            0.75m,
            3,
            1m,
            3,
            2,
            0.5m);
        var reaction = new ZoneReactionOptions(supplyDemand, 0.50m, 0.75m, 0m, 2);
        var approach = new ApproachQualityOptions(supplyDemand, 3);
        var context = new MultiTimeframeContextOptions([Timeframe.M15, Timeframe.H1, Timeframe.H4]);
        var setup = new SetupDetectionOptions(Timeframe.M15, 16);
        var decision = new DecisionScoringOptions(
            Timeframe.M15,
            ZoneMetricSelector.DepartureBodyAtr,
            ZoneScoreMapping(),
            ReactionMetricSelector.DirectionalWickRange,
            UnitFractionScoreMapping(),
            ApproachMetricSelector.DirectionalBarFraction,
            UnitFractionScoreMapping(),
            34m,
            33m,
            33m,
            50m);
        var tradePlan = new TradePlanOptions(0m, 2m, 1.5m);
        var sizing = new TradePlanSizingInput(100m, 1m, null);

        return new CoreE2EManifest(
            new ApprovedDatasetIdentity(
                Guid.Parse("de0166dd-a807-5ac6-bb96-836c156ced3e"),
                "binance-spot-xautusdt-15m-20260601-20260901-v1",
                "XAUTUSDT",
                Timeframe.M15,
                new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero),
                8_832,
                "SHA-256",
                "74926f08e8ccdc906c1d23ce5c53c86cea2a99b66468b3b1f4482e5faf1da0bc"),
            new Instrument("BINANCE", "XAUTUSDT", "XAUT", "USDT", "SPOT"),
            new DataProviderId("BINANCE_PUBLIC_DATA"),
            "binance-spot-xautusdt-15m-20260601-20260901-v1",
            feature,
            swing,
            supplyDemand,
            gap,
            liquidity,
            regime,
            spike,
            reaction,
            approach,
            context,
            setup,
            decision,
            tradePlan,
            sizing);
    }

    private static ScoreMapping ZoneScoreMapping() => new(
    [
        ScoreRange.Constant(null, false, 0m, false, 0m),
        ScoreRange.Interpolate(0m, true, 1m, false, 0m, 50m),
        ScoreRange.Interpolate(1m, true, 2m, false, 50m, 100m),
        ScoreRange.Constant(2m, true, null, false, 100m),
    ]);

    private static ScoreMapping UnitFractionScoreMapping() => new(
    [
        ScoreRange.Constant(null, false, 0m, false, 0m),
        ScoreRange.Interpolate(0m, true, 1m, false, 0m, 100m),
        ScoreRange.Constant(1m, true, null, false, 100m),
    ]);

    private string BuildCanonicalJson()
    {
        var payload = new
        {
            ManifestVersion,
            Purpose = "FIRST_CORE_REAL_DATA_E2E_RESEARCH_BASELINE",
            DefinitionVersions = new
            {
                P1 = CandleFeatureSeries.CurrentDefinitionVersion,
                P2 = SwingStructureResult.CurrentDefinitionVersion,
                P3 = SupplyDemandResult.CurrentDefinitionVersion,
                P4 = ZoneFreshnessResult.CurrentDefinitionVersion,
                P5 = GapImbalanceResult.CurrentDefinitionVersion,
                P6 = LiquiditySweepResult.CurrentDefinitionVersion,
                P7 = MarketRegimeSeries.CurrentDefinitionVersion,
                P8 = SpikeDisplacementResult.CurrentDefinitionVersion,
                P9 = ZoneReactionResult.CurrentDefinitionVersion,
                P10 = ApproachQualityResult.CurrentDefinitionVersion,
                P11 = MultiTimeframeContextResult.CurrentDefinitionVersion,
                P12 = SetupDetectionResult.CurrentDefinitionVersion,
                P13 = StrategyDecisionResult.CurrentDefinitionVersion,
                P14 = TradePlanEvaluationResult.CurrentDefinitionVersion,
            },
            Dataset = new
            {
                Dataset.DatasetDefinitionId,
                Dataset.DatasetVersion,
                Dataset.Symbol,
                TimeframeMinutes = Dataset.Timeframe.Minutes,
                Dataset.FromUtc,
                Dataset.ToUtc,
                Dataset.CandleCount,
                Dataset.HashAlgorithm,
                Dataset.ContentHash,
            },
            SourceIdentity = new
            {
                Instrument.Venue,
                Instrument.Symbol,
                Instrument.BaseAsset,
                Instrument.QuoteAsset,
                Instrument.InstrumentType,
                Provider = Provider.Value,
                SourceVersion,
            },
            Timeframes = ContextOptions.Timeframes.Select(value => value.Minutes).ToArray(),
            P1 = Feature(FeatureOptions),
            P2 = Swing(SwingOptions),
            P3 = SupplyDemand(SupplyDemandOptions),
            P4 = new { UsesExactP3P1OptionGraph = true },
            P5 = new { FeatureOptions = Feature(GapOptions.FeatureOptions), GapOptions.MinimumSizeAtr },
            P6 = Liquidity(LiquidityOptions),
            P7 = Regime(RegimeOptions),
            P8 = Spike(SpikeOptions),
            P9 = Reaction(ReactionOptions),
            P10 = new
            {
                SupplyDemandOptions = SupplyDemand(ApproachOptions.SupplyDemandOptions),
                ApproachOptions.LookbackBars,
            },
            P11 = new { Timeframes = ContextOptions.Timeframes.Select(value => value.Minutes).ToArray() },
            P12 = new { TimeframeMinutes = SetupOptions.Timeframe.Minutes, SetupOptions.MaxWatchingBars },
            P13 = new
            {
                EntryTimeframeMinutes = DecisionOptions.EntryTimeframe.Minutes,
                ZoneMetric = DecisionOptions.ZoneMetric.ToString(),
                ZoneMapping = Mapping(DecisionOptions.ZoneMapping),
                ReactionMetric = DecisionOptions.ReactionMetric.ToString(),
                ReactionMapping = Mapping(DecisionOptions.ReactionMapping),
                ApproachMetric = DecisionOptions.ApproachMetric.ToString(),
                ApproachMapping = Mapping(DecisionOptions.ApproachMapping),
                DecisionOptions.ZoneWeight,
                DecisionOptions.ReactionWeight,
                DecisionOptions.ApproachWeight,
                DecisionOptions.MinimumAcceptanceScore,
            },
            P14 = new
            {
                TradePlanOptions.StopBufferPrice,
                TradePlanOptions.TargetRMultiple,
                TradePlanOptions.MinimumGrossRR,
                SizingInput.RiskCapital,
                SizingInput.RiskValuePerPriceUnitPerQuantity,
                SizingInput.QuantityStep,
                AccountRiskCurrency,
                QuantityUnit,
                PriceUnit,
            },
            OperationalPolicy = new
            {
                AnalyticalOutputs = "READ_ONLY_IN_MEMORY",
                PersistP4 = false,
                ModifyResearch = false,
                ExecutionSimulation = false,
                StartP15 = false,
            },
        };

        return JsonSerializer.Serialize(payload);
    }

    private static object Feature(CandleFeatureOptions value) => new
    {
        value.AtrPeriod,
        value.AtrPercentileLookback,
    };

    private static object Swing(SwingStructureOptions value) => new
    {
        MicroWindow = new { value.MicroWindow.LeftBars, value.MicroWindow.RightBars },
        MinorWindow = new { value.MinorWindow.LeftBars, value.MinorWindow.RightBars },
        MajorWindow = new { value.MajorWindow.LeftBars, value.MajorWindow.RightBars },
        StructureDegree = value.StructureDegree.ToString(),
        value.EqualTolerance,
        value.BreakTolerance,
    };

    private static object SupplyDemand(SupplyDemandOptions value) => new
    {
        FeatureOptions = Feature(value.FeatureOptions),
        value.MaximumBaseCandles,
        value.BaseMaxRangeAtr,
        value.BaseMaxBodyRange,
        value.LegMinBodyAtr,
    };

    private static object Liquidity(LiquiditySweepOptions value) => new
    {
        SwingOptions = Swing(value.SwingOptions),
        value.PenetrationTolerance,
        value.IncludePreviousDayLevels,
    };

    private static object Regime(MarketRegimeOptions value) => new
    {
        SwingOptions = Swing(value.SwingOptions),
        FeatureOptions = Feature(value.FeatureOptions),
        value.TrendConfirmationBars,
        value.LowVolatilityEnter,
        value.LowVolatilityExit,
        value.HighVolatilityExit,
        value.HighVolatilityEnter,
    };

    private static object Spike(SpikeDisplacementOptions value) => new
    {
        FeatureOptions = Feature(value.FeatureOptions),
        SwingOptions = Swing(value.SwingOptions),
        value.MinimumRangeAtr,
        value.MinimumBodyAtr,
        value.MinimumBodyRange,
        value.MinimumDirectionalCloseLocation,
        value.SpeedLookbackBars,
        value.MinimumSpeedAtr,
        value.BreakoutLookbackBars,
        value.FollowThroughHorizonBars,
        value.MinimumFollowThroughAtr,
    };

    private static object Reaction(ZoneReactionOptions value) => new
    {
        SupplyDemandOptions = SupplyDemand(value.SupplyDemandOptions),
        value.MinimumRejectionWickRange,
        value.MinimumRejectionCloseLocation,
        value.MinimumRejectionPenetrationFraction,
        value.AcceptanceConsecutiveCloses,
    };

    private static object[] Mapping(ScoreMapping mapping) => mapping.Ranges.Select(value => new
    {
        value.LowerBound,
        value.IncludesLowerBound,
        value.UpperBound,
        value.IncludesUpperBound,
        Mode = value.Mode.ToString(),
        value.LowerScore,
        value.UpperScore,
    }).Cast<object>().ToArray();
}
