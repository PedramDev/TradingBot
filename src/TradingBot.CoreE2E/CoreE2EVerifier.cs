using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TradingBot.Analysis;
using TradingBot.Domain;
using TradingBot.Strategy;

namespace TradingBot.CoreE2E;

public sealed record CoreE2EPrefixCheck(
    DateTimeOffset AsOfUtc,
    int PrefixCandleCount,
    string FullProjectionSha256,
    string PrefixProjectionSha256,
    bool Passed);

public sealed record CoreE2EVerificationResult(
    CoreE2ERunResult Run,
    bool ReplayPassed,
    bool PrefixInvariancePassed,
    IReadOnlyList<CoreE2EPrefixCheck> PrefixChecks);

public sealed class CoreE2EVerifier
{
    public CoreE2EVerificationResult Verify(
        IReadOnlyList<Candle> canonicalM15,
        CoreE2EManifest manifest) => VerifyCore(canonicalM15, manifest, requireExactDataset: true);

    internal CoreE2EVerificationResult VerifyPrefixSource(
        IReadOnlyList<Candle> canonicalM15,
        CoreE2EManifest manifest) => VerifyCore(canonicalM15, manifest, requireExactDataset: false);

    private static CoreE2EVerificationResult VerifyCore(
        IReadOnlyList<Candle> canonicalM15,
        CoreE2EManifest manifest,
        bool requireExactDataset)
    {
        ArgumentNullException.ThrowIfNull(canonicalM15);
        ArgumentNullException.ThrowIfNull(manifest);
        var runner = new CoreE2ERunner();
        var full = requireExactDataset
            ? runner.Run(canonicalM15, manifest)
            : runner.RunPrefixForVerification(canonicalM15, manifest);
        var replay = requireExactDataset
            ? runner.Run(canonicalM15, CoreE2EManifest.CreateApproved())
            : runner.RunPrefixForVerification(canonicalM15, CoreE2EManifest.CreateApproved());
        var replayPassed = string.Equals(
            full.CanonicalSummaryJson,
            replay.CanonicalSummaryJson,
            StringComparison.Ordinal) &&
            string.Equals(full.SummarySha256, replay.SummarySha256, StringComparison.Ordinal);

        var timestamps = CheckpointTimestamps(canonicalM15, full);
        var checks = new List<CoreE2EPrefixCheck>(timestamps.Count);
        foreach (var timestamp in timestamps)
        {
            var prefix = canonicalM15
                .TakeWhile(value => value.CloseTimeUtc <= timestamp)
                .ToArray();
            var prefixRun = runner.RunPrefixForVerification(prefix, CoreE2EManifest.CreateApproved());
            var fullHash = CausalProjectionSha256(full, timestamp, manifest.ManifestSha256);
            var prefixHash = CausalProjectionSha256(prefixRun, timestamp, manifest.ManifestSha256);
            checks.Add(new CoreE2EPrefixCheck(
                timestamp,
                prefix.Length,
                fullHash,
                prefixHash,
                string.Equals(fullHash, prefixHash, StringComparison.Ordinal)));
        }

        var readOnlyChecks = Array.AsReadOnly(checks.ToArray());
        return new CoreE2EVerificationResult(
            full,
            replayPassed,
            readOnlyChecks.All(value => value.Passed),
            readOnlyChecks);
    }

    private static IReadOnlyList<DateTimeOffset> CheckpointTimestamps(
        IReadOnlyList<Candle> candles,
        CoreE2ERunResult full)
    {
        var result = new SortedSet<DateTimeOffset>();
        for (var quarter = 1; quarter <= 3; quarter++)
        {
            var count = candles.Count * quarter / 4;
            count -= count % 16;
            if (count > 0 && count < candles.Count)
            {
                result.Add(candles[count - 1].CloseTimeUtc);
            }
        }

        var triggerTimestamps = full.Artifacts.Setups.Events
            .Where(value => value.Kind == SetupEventKind.Triggered)
            .Select(value => value.AvailableAtUtc)
            .Distinct()
            .OrderBy(value => value)
            .ToArray();
        if (triggerTimestamps.Length > 0)
        {
            result.Add(triggerTimestamps[0]);
            result.Add(triggerTimestamps[triggerTimestamps.Length / 2]);
            result.Add(triggerTimestamps[^1]);
        }

        return result.ToArray();
    }

    private static string CausalProjectionSha256(
        CoreE2ERunResult run,
        DateTimeOffset asOfUtc,
        string manifestSha256)
    {
        var artifacts = run.Artifacts;
        var timeframes = artifacts.Timeframes
            .OrderBy(value => value.Key.Minutes)
            .Select(pair => new
            {
                TimeframeMinutes = pair.Key.Minutes,
                P1 = pair.Value.Features.Points
                    .Where(value => value.AvailableAtUtc <= asOfUtc)
                    .Select(value => new
                    {
                        value.AvailableAtUtc,
                        value.Range,
                        value.Body,
                        value.UpperWick,
                        value.LowerWick,
                        value.TrueRange,
                        Atr = Feature(value.Atr),
                        AtrPercentile = Feature(value.AtrPercentile),
                        RangeAtr = Feature(value.RangeAtr),
                        BodyAtr = Feature(value.BodyAtr),
                    }),
                P2Swings = pair.Value.Structure.Swings
                    .Where(value => value.AvailableAtUtc <= asOfUtc)
                    .Select(value => new
                    {
                        value.OccurredAtUtc,
                        value.ConfirmedAtUtc,
                        Side = value.Side.ToString(),
                        Degree = value.Degree.ToString(),
                        value.Price,
                        Label = value.Label.ToString(),
                    }),
                P2States = pair.Value.Structure.StateTransitions
                    .Where(value => value.AvailableAtUtc <= asOfUtc),
                P2Events = pair.Value.Structure.Events
                    .Where(value => value.AvailableAtUtc <= asOfUtc)
                    .Select(value => new
                    {
                        Kind = value.Kind.ToString(),
                        Direction = value.Direction.ToString(),
                        TargetOccurredAtUtc = value.Target.OccurredAtUtc,
                        value.Target.Price,
                        value.AvailableAtUtc,
                    }),
                P6Events = pair.Value.Liquidity.Events
                    .Where(value => value.AvailableAtUtc <= asOfUtc),
                P7 = pair.Value.Regime.Points
                    .Where(value => value.AvailableAtUtc <= asOfUtc)
                    .Select(value => new
                    {
                        value.AvailableAtUtc,
                        RawTrend = value.RawTrendCandidate.ToString(),
                        Trend = value.Trend.ToString(),
                        Volatility = value.Volatility.ToString(),
                        AtrPercentile = Feature(value.AtrPercentile),
                        value.LatestHighLabel,
                        value.LatestLowLabel,
                        value.ConfirmedHighCount,
                        value.ConfirmedLowCount,
                    }),
            });
        var payload = new
        {
            Version = "CORE_E2E_CAUSAL_PROJECTION.V1",
            ManifestSha256 = manifestSha256,
            AsOfUtc = asOfUtc,
            Timeframes = timeframes,
            P3Zones = artifacts.SupplyDemand.Zones
                .Where(value => value.AvailableAtUtc <= asOfUtc)
                .Select(value => new
                {
                    value.ZoneId,
                    Type = value.Type.ToString(),
                    Pattern = value.Pattern.ToString(),
                    Arrival = value.Arrival.CloseTimeUtc,
                    Base = value.BaseCandles.Select(candle => candle.CloseTimeUtc),
                    Departure = value.Departure.CloseTimeUtc,
                    value.Proximal,
                    value.Distal,
                    value.DepartureQuality,
                    value.ZoneWidthAtr,
                }),
            P3Events = artifacts.SupplyDemand.LifecycleEvents
                .Where(value => value.AvailableAtUtc <= asOfUtc)
                .Select(value => new
                {
                    value.Zone.ZoneId,
                    State = value.State.ToString(),
                    value.AvailableAtUtc,
                    InvalidationReason = value.InvalidationReason?.ToString(),
                }),
            P3Merges = artifacts.SupplyDemand.MergeSnapshots
                .Where(value => value.AvailableAtUtc <= asOfUtc),
            P3Nested = artifacts.SupplyDemand.NestedRelationships
                .Where(value => value.AvailableAtUtc <= asOfUtc),
            P4Events = artifacts.Freshness.Events
                .Where(value => value.AvailableAtUtc <= asOfUtc)
                .Select(value => new
                {
                    value.Zone.ZoneId,
                    Kind = value.Kind.ToString(),
                    State = value.State.ToString(),
                    value.AvailableAtUtc,
                    value.AgeBars,
                    value.TouchOrdinal,
                    ContactMode = value.ContactMode?.ToString(),
                    Penetration = ZoneMetric(value.PenetrationFraction),
                    value.IsFtb,
                }),
            P5Events = artifacts.Gaps.Events
                .Where(value => value.AvailableAtUtc <= asOfUtc)
                .Select(value => new
                {
                    value.Gap.GapId,
                    Direction = value.Gap.Direction.ToString(),
                    value.Gap.LowerBound,
                    value.Gap.UpperBound,
                    Kind = value.Kind.ToString(),
                    State = value.State.ToString(),
                    value.FillFraction,
                    value.AvailableAtUtc,
                }),
            P8Spikes = artifacts.Spikes.Spikes
                .Where(value => value.AvailableAtUtc <= asOfUtc)
                .Select(value => new
                {
                    value.AvailableAtUtc,
                    Direction = value.Direction.ToString(),
                    RangeAtr = Feature(value.RangeAtr),
                    BodyAtr = Feature(value.BodyAtr),
                    BodyRange = Feature(value.BodyRange),
                    CloseLocation = Feature(value.DirectionalCloseLocation),
                }),
            P8Events = artifacts.Spikes.Events
                .Where(value => value.AvailableAtUtc <= asOfUtc)
                .Select(value => new
                {
                    value.Candidate.CandidateId,
                    Kind = value.Kind.ToString(),
                    State = value.State.ToString(),
                    value.AvailableAtUtc,
                    value.IsExhaustionCandidate,
                }),
            P9TouchObservations = artifacts.Reactions.TouchObservations
                .Where(value => value.AvailableAtUtc <= asOfUtc)
                .Select(value => new
                {
                    value.Interaction.InteractionId,
                    value.Interaction.Zone.ZoneId,
                    value.AvailableAtUtc,
                    Wick = Feature(value.DirectionalWickRange),
                    CloseLocation = Feature(value.DirectionalCloseLocation),
                    Penetration = ZoneMetric(value.PenetrationFraction),
                    value.InsideCloseStreak,
                    Classification = value.Classification.ToString(),
                }),
            P9Events = artifacts.Reactions.Events
                .Where(value => value.AvailableAtUtc <= asOfUtc)
                .Select(value => new
                {
                    value.Interaction.InteractionId,
                    Kind = value.Kind.ToString(),
                    State = value.State.ToString(),
                    value.AvailableAtUtc,
                    value.InsideCloseStreak,
                }),
            P10 = artifacts.Approaches.Observations
                .Where(value => value.AvailableAtUtc <= asOfUtc)
                .Select(value => new
                {
                    value.Zone.ZoneId,
                    value.TouchOrdinal,
                    value.AvailableAtUtc,
                    NetMovementAtr = Feature(value.NetMovementAtr),
                    AverageSpeedAtrPerBar = Feature(value.AverageSpeedAtrPerBar),
                    DirectionalBarFraction = Feature(value.DirectionalBarFraction),
                    AverageRangeAtr = Feature(value.AverageRangeAtr),
                    RangeChangeRatio = Feature(value.RangeChangeRatio),
                    RangeContractionFraction = Feature(value.RangeContractionFraction),
                    DistanceToZoneAtr = Feature(value.DistanceToZoneAtr),
                }),
            P11 = artifacts.Contexts
                .Where(value => value.AsOfUtc <= asOfUtc)
                .Select(value => new
                {
                    value.AsOfUtc,
                    Relationship = value.Relationship.ToString(),
                    Slices = value.Slices.Select(slice => new
                    {
                        TimeframeMinutes = slice.Timeframe.Minutes,
                        Status = slice.Status.ToString(),
                        Direction = slice.Direction.ToString(),
                        slice.SourceStateAvailableAtUtc,
                    }),
                }),
            P12 = artifacts.Setups.Events
                .Where(value => value.AvailableAtUtc <= asOfUtc)
                .Select(value => new
                {
                    SetupId = value.Setup.SetupId.Value,
                    Kind = value.Kind.ToString(),
                    State = value.State.ToString(),
                    value.AvailableAtUtc,
                }),
            P13 = run.Decisions
                .Where(value => value.DecisionTimestamp <= asOfUtc)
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
            P14 = run.TradePlanEvaluations
                .Where(value => value.Decision.DecisionTimestamp <= asOfUtc)
                .Select(value => new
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
        var json = JsonSerializer.Serialize(payload);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    private static object Feature(FeatureValue value) => new
    {
        Status = value.Status.ToString(),
        value.Value,
    };

    private static object ZoneMetric(Analysis.ZoneMetric value) => new
    {
        Status = value.Status.ToString(),
        value.Value,
    };
}
