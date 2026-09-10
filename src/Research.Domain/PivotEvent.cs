namespace Research.Domain.Pivots;

public enum PivotKind
{
    High,
    Low
}

public enum PivotLevel
{
    Minor,
    Major
}

public sealed record PivotEvent(
    Guid PivotId,
    string StrategyCode,
    int RulesetVersion,
    string Symbol,
    string Timeframe,
    PivotKind Kind,
    PivotLevel Level,
    long OccurrenceIndex,
    long ConfirmationIndex,
    DateTimeOffset OccurrenceTimeUtc,
    DateTimeOffset ConfirmationTimeUtc,
    decimal Price,
    Guid? BasePivotId,
    Guid? PreviousOppositePivotId)
{
    public DateTimeOffset? RetracementConfirmationTimeUtc { get; init; }
    public DateTimeOffset? MacdSignChangeTimeUtc { get; init; }
}
