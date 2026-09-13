namespace TradingBot.Strategy;

public readonly record struct DecisionId
{
    public DecisionId(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length != 64 || value.Any(character =>
                character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
        {
            throw new ArgumentException(
                "Decision ID must be exactly 64 lowercase hexadecimal characters.",
                nameof(value));
        }

        Value = value;
    }

    public string Value { get; }

    public override string ToString() => Value;
}

public enum StrategyDecisionType
{
    Buy = 0,
    Sell = 1,
    NoTrade = 2,
}

public enum ScoreFamily
{
    Zone = 0,
    Reaction = 1,
    Approach = 2,
}

public enum ZoneMetricSelector
{
    DepartureBodyAtr = 0,
    DepartureRangeAtr = 1,
    DepartureCloseBeyondBaseAtr = 2,
    ZoneWidthAtr = 3,
}

public enum ReactionMetricSelector
{
    DirectionalWickRange = 0,
    DirectionalCloseLocation = 1,
    PenetrationFraction = 2,
    InsideCloseStreak = 3,
}

public enum ApproachMetricSelector
{
    NetMovementAtr = 0,
    AverageSpeedAtrPerBar = 1,
    DirectionalBarFraction = 2,
    AverageRangeAtr = 3,
    RangeChangeRatio = 4,
    RangeContractionFraction = 5,
    DistanceToZoneAtr = 6,
}

public enum StrategyReasonCode
{
    P13ContextMissing = 0,
    P13ContextNeutral = 1,
    P13ContextConflict = 2,
    P13ContextOpposed = 3,
    P13ReactionMissing = 4,
    P13ApproachMissing = 5,
    P13ScoreComponentMissing = 6,
    P13ScoreBelowThreshold = 7,
    P13Accepted = 8,
}

public enum DecisionGateKind
{
    Context = 0,
    ReactionEvidence = 1,
    ApproachEvidence = 2,
    ZoneEvidence = 3,
    ScoreThreshold = 4,
}

public enum ScoringEvidenceStatus
{
    Available = 0,
    InsufficientHistory = 1,
    ZeroDenominator = 2,
    NotObserved = 3,
    Missing = 4,
}
