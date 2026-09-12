using TradingBot.Domain;

namespace TradingBot.Analysis;

public sealed record ApproachQualityObservation
{
    internal ApproachQualityObservation(
        ZoneFreshnessEvent touch,
        IReadOnlyList<Candle> window,
        DateTimeOffset? windowAvailableAtUtc,
        FeatureValue netMovementAtr,
        FeatureValue averageSpeedAtrPerBar,
        FeatureValue directionalBarFraction,
        FeatureValue averageRangeAtr,
        FeatureValue rangeChangeRatio,
        FeatureValue rangeContractionFraction,
        FeatureValue distanceToZoneAtr)
    {
        ArgumentNullException.ThrowIfNull(touch);
        if (touch.Kind is not (ZoneFreshnessEventKind.FirstTouch or ZoneFreshnessEventKind.Retested) ||
            touch.TouchOrdinal is null)
        {
            throw new ArgumentException("Approach observations require P4 touch provenance.", nameof(touch));
        }

        Touch = touch;
        TouchOrdinal = touch.TouchOrdinal.Value;
        Window = window;
        WindowAvailableAtUtc = windowAvailableAtUtc;
        NetMovementAtr = netMovementAtr;
        AverageSpeedAtrPerBar = averageSpeedAtrPerBar;
        DirectionalBarFraction = directionalBarFraction;
        AverageRangeAtr = averageRangeAtr;
        RangeChangeRatio = rangeChangeRatio;
        RangeContractionFraction = rangeContractionFraction;
        DistanceToZoneAtr = distanceToZoneAtr;
    }

    public ZoneFreshnessEvent Touch { get; }

    public SupplyDemandZone Zone => Touch.Zone;

    public int TouchOrdinal { get; }

    public bool IsFtb => Touch.IsFtb;

    public IReadOnlyList<Candle> Window { get; }

    public DateTimeOffset? WindowAvailableAtUtc { get; }

    public DateTimeOffset AvailableAtUtc => Touch.AvailableAtUtc;

    public FeatureValue NetMovementAtr { get; }

    public FeatureValue AverageSpeedAtrPerBar { get; }

    public FeatureValue DirectionalBarFraction { get; }

    public FeatureValue AverageRangeAtr { get; }

    public FeatureValue RangeChangeRatio { get; }

    public FeatureValue RangeContractionFraction { get; }

    public FeatureValue DistanceToZoneAtr { get; }
}

public sealed class ApproachQualityResult
{
    internal ApproachQualityResult(
        ApproachQualityOptions options,
        ZoneFreshnessResult freshness,
        IReadOnlyList<ApproachQualityObservation> observations)
    {
        Options = options;
        Freshness = freshness;
        Observations = observations;
    }

    public const string CurrentDefinitionVersion = "P10.APPROACH_QUALITY.V1";

    public string DefinitionVersion => CurrentDefinitionVersion;

    public string CandleFeatureDefinitionVersion => CandleFeatureSeries.CurrentDefinitionVersion;

    public string SupplyDemandDefinitionVersion => SupplyDemandResult.CurrentDefinitionVersion;

    public string ZoneFreshnessDefinitionVersion => ZoneFreshnessResult.CurrentDefinitionVersion;

    public ApproachQualityOptions Options { get; }

    public ZoneFreshnessResult Freshness { get; }

    public IReadOnlyList<ApproachQualityObservation> Observations { get; }
}
