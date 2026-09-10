using TradingBot.Domain;

namespace TradingBot.MarketData;

public sealed record CandleIdentity(
    Instrument Instrument,
    Timeframe Timeframe,
    DateTimeOffset OpenTimeUtc,
    DataProviderId Provider);

public sealed record DuplicateCandle(CandleIdentity Identity)
{
    public DateTimeOffset OpenTimeUtc => Identity.OpenTimeUtc;
}

public sealed record OutOfOrderCandle(
    DateTimeOffset PreviousOpenTimeUtc,
    DateTimeOffset CurrentOpenTimeUtc);

public sealed record MissingCandleInterval(DateTimeOffset ExpectedOpenTimeUtc);

public sealed record CandleQualityReport(
    IReadOnlyList<DuplicateCandle> Duplicates,
    IReadOnlyList<OutOfOrderCandle> OutOfOrder,
    IReadOnlyList<MissingCandleInterval> MissingIntervals)
{
    public bool HasIssues =>
        Duplicates.Count > 0 || OutOfOrder.Count > 0 || MissingIntervals.Count > 0;
}
