using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TradingBot.Analysis;
using TradingBot.Domain;
using TradingBot.MarketData;
using TradingBot.Strategy;

namespace TradingBot.CoreE2E;

public enum CoreE2EStage
{
    P1 = 1,
    P2 = 2,
    P3 = 3,
    P4 = 4,
    P5 = 5,
    P6 = 6,
    P7 = 7,
    P8 = 8,
    P9 = 9,
    P10 = 10,
    P11 = 11,
    P12 = 12,
    P13 = 13,
    P14 = 14,
}

public sealed record CoreE2EStageReport(
    CoreE2EStage Stage,
    string DefinitionVersion,
    IReadOnlyDictionary<string, int> Counts);

public sealed class CoreE2ERunResult
{
    internal CoreE2ERunResult(
        IReadOnlyDictionary<string, int> timeframeCandleCounts,
        IReadOnlyList<CoreE2EStageReport> stages,
        IReadOnlyList<StrategyDecision> decisions,
        IReadOnlyList<TradePlanEvaluationResult> tradePlanEvaluations,
        PipelineArtifacts artifacts,
        string canonicalSummaryJson)
    {
        TimeframeCandleCounts = timeframeCandleCounts;
        Stages = stages;
        Decisions = decisions;
        TradePlanEvaluations = tradePlanEvaluations;
        Artifacts = artifacts;
        CanonicalSummaryJson = canonicalSummaryJson;
        SummarySha256 = Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes(canonicalSummaryJson)));
    }

    public IReadOnlyDictionary<string, int> TimeframeCandleCounts { get; }

    public IReadOnlyList<CoreE2EStageReport> Stages { get; }

    public IReadOnlyList<StrategyDecision> Decisions { get; }

    public IReadOnlyList<TradePlanEvaluationResult> TradePlanEvaluations { get; }

    public string CanonicalSummaryJson { get; }

    public string SummarySha256 { get; }

    internal PipelineArtifacts Artifacts { get; }
}

internal sealed record TimeframeArtifacts(
    IReadOnlyList<Candle> Candles,
    CandleFeatureSeries Features,
    SwingStructureResult Structure,
    LiquiditySweepResult Liquidity,
    MarketRegimeSeries Regime);

internal sealed record PipelineArtifacts(
    IReadOnlyDictionary<Timeframe, TimeframeArtifacts> Timeframes,
    SupplyDemandResult SupplyDemand,
    ZoneFreshnessResult Freshness,
    GapImbalanceResult Gaps,
    SpikeDisplacementResult Spikes,
    ZoneReactionResult Reactions,
    ApproachQualityResult Approaches,
    SetupDetectionResult Setups,
    IReadOnlyList<MultiTimeframeContextResult> Contexts);

public sealed class CoreE2ERunner
{
    public CoreE2ERunResult Run(
        IReadOnlyList<Candle> canonicalM15,
        CoreE2EManifest manifest) => RunCore(canonicalM15, manifest, requireExactDataset: true);

    internal CoreE2ERunResult RunPrefixForVerification(
        IReadOnlyList<Candle> canonicalM15,
        CoreE2EManifest manifest) => RunCore(canonicalM15, manifest, requireExactDataset: false);

    private static CoreE2ERunResult RunCore(
        IReadOnlyList<Candle> canonicalM15,
        CoreE2EManifest manifest,
        bool requireExactDataset)
    {
        ArgumentNullException.ThrowIfNull(canonicalM15);
        ArgumentNullException.ThrowIfNull(manifest);
        ValidateSource(canonicalM15, manifest, requireExactDataset);

        var h1 = CandleResampler.Resample(canonicalM15, Timeframe.H1);
        var h4 = CandleResampler.Resample(canonicalM15, Timeframe.H4);
        var timeframeArtifacts = new Dictionary<Timeframe, TimeframeArtifacts>
        {
            [Timeframe.M15] = AnalyzeTimeframe(canonicalM15, manifest),
            [Timeframe.H1] = AnalyzeTimeframe(h1, manifest),
            [Timeframe.H4] = AnalyzeTimeframe(h4, manifest),
        };

        var freshness = ZoneFreshnessAnalyzer.Analyze(canonicalM15, manifest.SupplyDemandOptions);
        var supplyDemand = freshness.SupplyDemand;
        var gaps = GapImbalanceAnalyzer.Analyze(canonicalM15, manifest.GapOptions);
        var spikes = SpikeDisplacementAnalyzer.Analyze(canonicalM15, manifest.SpikeOptions);
        var reactions = ZoneReactionAnalyzer.Analyze(
            canonicalM15,
            freshness,
            manifest.ReactionOptions);
        var approaches = ApproachQualityAnalyzer.Analyze(
            canonicalM15,
            freshness,
            manifest.ApproachOptions);
        var asOfUtc = canonicalM15[^1].CloseTimeUtc;
        var setups = SetupDetector.Detect(
            canonicalM15,
            freshness,
            manifest.SetupOptions,
            asOfUtc);

        var sources = manifest.ContextOptions.Timeframes
            .Select(timeframe =>
            {
                var artifact = timeframeArtifacts[timeframe];
                return new TimeframeContextSource(
                    timeframe,
                    artifact.Candles,
                    artifact.Regime,
                    artifact.Structure,
                    artifact.Liquidity);
            })
            .ToArray();
        var sourceIdentity = new ContextSourceIdentity(
            manifest.Instrument,
            manifest.Provider,
            manifest.SourceVersion);
        var triggerTimestamps = setups.Events
            .Where(value => value.Kind == SetupEventKind.Triggered)
            .Select(value => value.AvailableAtUtc)
            .Distinct()
            .OrderBy(value => value)
            .ToArray();
        var contexts = new List<MultiTimeframeContextResult>(triggerTimestamps.Length);
        var decisions = new List<StrategyDecision>();
        foreach (var timestamp in triggerTimestamps)
        {
            var context = MultiTimeframeContextBuilder.Build(
                sources,
                manifest.ContextOptions,
                timestamp,
                sourceIdentity);
            contexts.Add(context);
            decisions.AddRange(StrategyDecisionEvaluator.Evaluate(
                setups,
                freshness,
                reactions,
                approaches,
                context,
                manifest.DecisionOptions,
                timestamp).Decisions);
        }

        var evaluations = decisions
            .Select(value => TradePlanEvaluator.Evaluate(
                value,
                manifest.TradePlanOptions,
                manifest.SizingInput))
            .ToArray();
        var artifacts = new PipelineArtifacts(
            new ReadOnlyDictionary<Timeframe, TimeframeArtifacts>(timeframeArtifacts),
            supplyDemand,
            freshness,
            gaps,
            spikes,
            reactions,
            approaches,
            setups,
            Array.AsReadOnly(contexts.ToArray()));
        var reports = BuildReports(artifacts, decisions, evaluations);
        var timeframeCounts = ReadOnlyCounts(new Dictionary<string, int>
        {
            ["M15"] = canonicalM15.Count,
            ["H1"] = h1.Count,
            ["H4"] = h4.Count,
        });
        var readOnlyDecisions = Array.AsReadOnly(decisions.ToArray());
        var readOnlyEvaluations = Array.AsReadOnly(evaluations);
        var summary = BuildCanonicalSummary(
            manifest,
            timeframeCounts,
            reports,
            readOnlyDecisions,
            readOnlyEvaluations);
        return new CoreE2ERunResult(
            timeframeCounts,
            reports,
            readOnlyDecisions,
            readOnlyEvaluations,
            artifacts,
            summary);
    }

    private static TimeframeArtifacts AnalyzeTimeframe(
        IReadOnlyList<Candle> candles,
        CoreE2EManifest manifest) => new(
        candles,
        CandleFeatureCalculator.Calculate(candles, manifest.FeatureOptions),
        SwingStructureAnalyzer.Analyze(candles, manifest.SwingOptions),
        LiquiditySweepAnalyzer.Analyze(candles, manifest.LiquidityOptions),
        MarketRegimeAnalyzer.Analyze(candles, manifest.RegimeOptions));

    private static void ValidateSource(
        IReadOnlyList<Candle> candles,
        CoreE2EManifest manifest,
        bool requireExactDataset)
    {
        if (candles.Count == 0 ||
            candles[0].OpenTimeUtc != manifest.Dataset.FromUtc ||
            candles[^1].CloseTimeUtc > manifest.Dataset.ToUtc ||
            (requireExactDataset &&
                (candles.Count != manifest.Dataset.CandleCount ||
                 candles[^1].CloseTimeUtc != manifest.Dataset.ToUtc)) ||
            candles.Any(value =>
                value.Instrument != manifest.Instrument ||
                value.Provider != manifest.Provider ||
                !string.Equals(value.SourceVersion, manifest.SourceVersion, StringComparison.Ordinal) ||
                value.Timeframe != Timeframe.M15))
        {
            throw new InvalidDataException("Core E2E input does not match the approved source identity, timeframe, or coverage.");
        }
    }

    private static IReadOnlyList<CoreE2EStageReport> BuildReports(
        PipelineArtifacts artifacts,
        IReadOnlyList<StrategyDecision> decisions,
        IReadOnlyList<TradePlanEvaluationResult> evaluations)
    {
        var m15 = artifacts.Timeframes[Timeframe.M15];
        var allTimeframes = artifacts.Timeframes.Values.ToArray();
        var reports = new[]
        {
            Report(CoreE2EStage.P1, CandleFeatureSeries.CurrentDefinitionVersion,
                ("Points", allTimeframes.Sum(value => value.Features.Points.Count)),
                ("M15Points", m15.Features.Points.Count)),
            Report(CoreE2EStage.P2, SwingStructureResult.CurrentDefinitionVersion,
                ("Swings", allTimeframes.Sum(value => value.Structure.Swings.Count)),
                ("StateTransitions", allTimeframes.Sum(value => value.Structure.StateTransitions.Count)),
                ("Events", allTimeframes.Sum(value => value.Structure.Events.Count))),
            Report(CoreE2EStage.P3, SupplyDemandResult.CurrentDefinitionVersion,
                ("Zones", artifacts.SupplyDemand.Zones.Count),
                ("LifecycleEvents", artifacts.SupplyDemand.LifecycleEvents.Count),
                ("MergeSnapshots", artifacts.SupplyDemand.MergeSnapshots.Count),
                ("NestedRelationships", artifacts.SupplyDemand.NestedRelationships.Count)),
            Report(CoreE2EStage.P4, ZoneFreshnessResult.CurrentDefinitionVersion,
                ("ZoneSnapshots", artifacts.Freshness.Zones.Count),
                ("Events", artifacts.Freshness.Events.Count),
                ("FirstTouches", artifacts.Freshness.Events.Count(value => value.Kind == ZoneFreshnessEventKind.FirstTouch)),
                ("Retests", artifacts.Freshness.Events.Count(value => value.Kind == ZoneFreshnessEventKind.Retested))),
            Report(CoreE2EStage.P5, GapImbalanceResult.CurrentDefinitionVersion,
                ("Gaps", artifacts.Gaps.Gaps.Count),
                ("Events", artifacts.Gaps.Events.Count)),
            Report(CoreE2EStage.P6, LiquiditySweepResult.CurrentDefinitionVersion,
                ("Levels", allTimeframes.Sum(value => value.Liquidity.Levels.Count)),
                ("Events", allTimeframes.Sum(value => value.Liquidity.Events.Count))),
            Report(CoreE2EStage.P7, MarketRegimeSeries.CurrentDefinitionVersion,
                ("Points", allTimeframes.Sum(value => value.Regime.Points.Count)),
                ("Bull", allTimeframes.Sum(value => value.Regime.Points.Count(point => point.Trend == TrendRegime.BullTrend))),
                ("Bear", allTimeframes.Sum(value => value.Regime.Points.Count(point => point.Trend == TrendRegime.BearTrend))),
                ("Range", allTimeframes.Sum(value => value.Regime.Points.Count(point => point.Trend == TrendRegime.Range))),
                ("Transition", allTimeframes.Sum(value => value.Regime.Points.Count(point => point.Trend == TrendRegime.Transition))),
                ("InsufficientHistory", allTimeframes.Sum(value => value.Regime.Points.Count(point => point.Trend == TrendRegime.InsufficientHistory)))),
            Report(CoreE2EStage.P8, SpikeDisplacementResult.CurrentDefinitionVersion,
                ("Spikes", artifacts.Spikes.Spikes.Count),
                ("Displacements", artifacts.Spikes.Displacements.Count),
                ("Events", artifacts.Spikes.Events.Count)),
            Report(CoreE2EStage.P9, ZoneReactionResult.CurrentDefinitionVersion,
                ("TouchObservations", artifacts.Reactions.TouchObservations.Count),
                ("Reactions", artifacts.Reactions.Reactions.Count),
                ("Events", artifacts.Reactions.Events.Count)),
            Report(CoreE2EStage.P10, ApproachQualityResult.CurrentDefinitionVersion,
                ("Observations", artifacts.Approaches.Observations.Count),
                ("Available", artifacts.Approaches.Observations.Count(value => value.NetMovementAtr.Status == FeatureValueStatus.Available)),
                ("Insufficient", artifacts.Approaches.Observations.Count(value => value.NetMovementAtr.Status != FeatureValueStatus.Available))),
            Report(CoreE2EStage.P11, MultiTimeframeContextResult.CurrentDefinitionVersion,
                ("ContextEvaluations", artifacts.Contexts.Count),
                ("Slices", artifacts.Contexts.Sum(value => value.Slices.Count)),
                ("AlignedBullish", artifacts.Contexts.Count(value => value.Relationship == MultiTimeframeRelationship.AlignedBullish)),
                ("AlignedBearish", artifacts.Contexts.Count(value => value.Relationship == MultiTimeframeRelationship.AlignedBearish)),
                ("Mixed", artifacts.Contexts.Count(value => value.Relationship == MultiTimeframeRelationship.Mixed)),
                ("Neutral", artifacts.Contexts.Count(value => value.Relationship == MultiTimeframeRelationship.Neutral)),
                ("InsufficientData", artifacts.Contexts.Count(value => value.Relationship == MultiTimeframeRelationship.InsufficientData))),
            Report(CoreE2EStage.P12, SetupDetectionResult.CurrentDefinitionVersion,
                ("Setups", artifacts.Setups.Setups.Count),
                ("Events", artifacts.Setups.Events.Count),
                ("Triggered", artifacts.Setups.Setups.Count(value => value.State == SetupState.Triggered)),
                ("Rejected", artifacts.Setups.Setups.Count(value => value.State == SetupState.Rejected)),
                ("Expired", artifacts.Setups.Setups.Count(value => value.State == SetupState.Expired)),
                ("Watching", artifacts.Setups.Setups.Count(value => value.State == SetupState.Watching))),
            Report(CoreE2EStage.P13, StrategyDecisionResult.CurrentDefinitionVersion,
                ("Decisions", decisions.Count),
                ("Buy", decisions.Count(value => value.Decision == StrategyDecisionType.Buy)),
                ("Sell", decisions.Count(value => value.Decision == StrategyDecisionType.Sell)),
                ("NoTrade", decisions.Count(value => value.Decision == StrategyDecisionType.NoTrade))),
            Report(CoreE2EStage.P14, TradePlanEvaluationResult.CurrentDefinitionVersion,
                ("Evaluations", evaluations.Count),
                ("Planned", evaluations.Count(value => value.State == TradePlanEvaluationState.Planned)),
                ("Rejected", evaluations.Count(value => value.State == TradePlanEvaluationState.Rejected)),
                ("Ineligible", evaluations.Count(value => value.State == TradePlanEvaluationState.Ineligible))),
        };
        return Array.AsReadOnly(reports);
    }

    private static CoreE2EStageReport Report(
        CoreE2EStage stage,
        string version,
        params (string Name, int Count)[] counts) => new(
        stage,
        version,
        ReadOnlyCounts(counts.ToDictionary(value => value.Name, value => value.Count, StringComparer.Ordinal)));

    private static IReadOnlyDictionary<string, int> ReadOnlyCounts(IDictionary<string, int> counts) =>
        new ReadOnlyDictionary<string, int>(counts
            .OrderBy(value => value.Key, StringComparer.Ordinal)
            .ToDictionary(value => value.Key, value => value.Value, StringComparer.Ordinal));

    private static string BuildCanonicalSummary(
        CoreE2EManifest manifest,
        IReadOnlyDictionary<string, int> timeframeCounts,
        IReadOnlyList<CoreE2EStageReport> reports,
        IReadOnlyList<StrategyDecision> decisions,
        IReadOnlyList<TradePlanEvaluationResult> evaluations)
    {
        var payload = new
        {
            Version = "CORE_E2E_SUMMARY.V1",
            manifest.ManifestSha256,
            TimeframeCandleCounts = timeframeCounts,
            Stages = reports.Select(value => new
            {
                Stage = value.Stage.ToString(),
                value.DefinitionVersion,
                value.Counts,
            }),
            Decisions = decisions
                .OrderBy(value => value.DecisionTimestamp)
                .ThenBy(value => value.SetupId.Value, StringComparer.Ordinal)
                .Select(value => new
                {
                    DecisionId = value.DecisionId.Value,
                    SetupId = value.SetupId.Value,
                    value.DecisionTimestamp,
                    Decision = value.Decision.ToString(),
                    value.ZoneScore,
                    value.ReactionScore,
                    value.ApproachScore,
                    value.TotalScore,
                    Reasons = value.ReasonCodes.Select(reason => reason.ToString()),
                    value.Rank,
                }),
            TradePlans = evaluations.Select(value => new
            {
                DecisionId = value.Decision.DecisionId.Value,
                State = value.State.ToString(),
                PlanId = value.Plan?.PlanId.Value,
                Rejection = value.Rejection?.Reason.ToString(),
                Entry = value.Plan?.EntryPrice ?? value.Rejection?.EntryPrice,
                Stop = value.Plan?.StopPrice ?? value.Rejection?.StopPrice,
                Target = value.Plan?.TargetPrice ?? value.Rejection?.TargetPrice,
                GrossRR = value.Plan?.GrossRR ?? value.Rejection?.GrossRR,
                Quantity = value.Plan?.Quantity ?? value.Rejection?.Quantity,
            }),
        };
        return JsonSerializer.Serialize(payload);
    }
}
