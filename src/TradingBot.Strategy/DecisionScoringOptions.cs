using TradingBot.Domain;

namespace TradingBot.Strategy;

public sealed class DecisionScoringOptions
{
    public DecisionScoringOptions(
        Timeframe entryTimeframe,
        ZoneMetricSelector zoneMetric,
        ScoreMapping zoneMapping,
        ReactionMetricSelector reactionMetric,
        ScoreMapping reactionMapping,
        ApproachMetricSelector approachMetric,
        ScoreMapping approachMapping,
        decimal zoneWeight,
        decimal reactionWeight,
        decimal approachWeight,
        decimal minimumAcceptanceScore)
    {
        if (entryTimeframe.Minutes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(entryTimeframe));
        }

        ArgumentNullException.ThrowIfNull(zoneMapping);
        ArgumentNullException.ThrowIfNull(reactionMapping);
        ArgumentNullException.ThrowIfNull(approachMapping);
        if (!Enum.IsDefined(zoneMetric) ||
            !Enum.IsDefined(reactionMetric) ||
            !Enum.IsDefined(approachMetric))
        {
            throw new ArgumentOutOfRangeException(nameof(zoneMetric), "Metric selectors must be defined.");
        }

        if (zoneWeight < 0m || reactionWeight < 0m || approachWeight < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(zoneWeight), "Weights must be non-negative.");
        }

        if (checked(zoneWeight + reactionWeight + approachWeight) != 100m)
        {
            throw new ArgumentException("Configured score weights must sum exactly to 100.");
        }

        if (minimumAcceptanceScore is < 0m or > 100m)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumAcceptanceScore));
        }

        EntryTimeframe = entryTimeframe;
        ZoneMetric = zoneMetric;
        ZoneMapping = zoneMapping;
        ReactionMetric = reactionMetric;
        ReactionMapping = reactionMapping;
        ApproachMetric = approachMetric;
        ApproachMapping = approachMapping;
        ZoneWeight = zoneWeight;
        ReactionWeight = reactionWeight;
        ApproachWeight = approachWeight;
        MinimumAcceptanceScore = minimumAcceptanceScore;
        ConfigurationFingerprint = CanonicalDecisionIdentity.ConfigurationFingerprint(this);
    }

    public Timeframe EntryTimeframe { get; }

    public ZoneMetricSelector ZoneMetric { get; }

    public ScoreMapping ZoneMapping { get; }

    public ReactionMetricSelector ReactionMetric { get; }

    public ScoreMapping ReactionMapping { get; }

    public ApproachMetricSelector ApproachMetric { get; }

    public ScoreMapping ApproachMapping { get; }

    public decimal ZoneWeight { get; }

    public decimal ReactionWeight { get; }

    public decimal ApproachWeight { get; }

    public decimal MinimumAcceptanceScore { get; }

    public string ConfigurationFingerprint { get; }
}
