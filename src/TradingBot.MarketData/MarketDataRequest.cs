using TradingBot.Domain;

namespace TradingBot.MarketData;

public sealed record MarketDataRequest
{
    public MarketDataRequest(
        Instrument instrument,
        Timeframe timeframe,
        DateTimeOffset fromInclusiveUtc,
        DateTimeOffset toExclusiveUtc)
    {
        ArgumentNullException.ThrowIfNull(instrument);

        if (timeframe.Minutes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(timeframe));
        }

        if (fromInclusiveUtc.Offset != TimeSpan.Zero || toExclusiveUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Market-data request timestamps must have UTC offset zero.");
        }

        if (toExclusiveUtc <= fromInclusiveUtc)
        {
            throw new ArgumentException("The exclusive end must be later than the inclusive start.");
        }

        Instrument = instrument;
        Timeframe = timeframe;
        FromInclusiveUtc = fromInclusiveUtc;
        ToExclusiveUtc = toExclusiveUtc;
    }

    public Instrument Instrument { get; }

    public Timeframe Timeframe { get; }

    public DateTimeOffset FromInclusiveUtc { get; }

    public DateTimeOffset ToExclusiveUtc { get; }
}
