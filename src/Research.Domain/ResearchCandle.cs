namespace Research.Domain.MarketData;

public sealed record ResearchCandle
{
    public ResearchCandle(
        string symbol,
        string timeframe,
        long sequence,
        DateTimeOffset openTimeUtc,
        DateTimeOffset closeTimeUtc,
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        decimal? volume,
        string? datasetVersion = null)
    {
        if (string.IsNullOrWhiteSpace(symbol))
        {
            throw new ArgumentException("Symbol is required.", nameof(symbol));
        }

        if (string.IsNullOrWhiteSpace(timeframe))
        {
            throw new ArgumentException("Timeframe is required.", nameof(timeframe));
        }

        if (sequence < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sequence));
        }

        EnsureUtc(openTimeUtc, nameof(openTimeUtc));
        EnsureUtc(closeTimeUtc, nameof(closeTimeUtc));

        if (closeTimeUtc <= openTimeUtc)
        {
            throw new ArgumentOutOfRangeException(nameof(closeTimeUtc), "Close time must follow open time.");
        }

        if (high < open || high < close || high < low)
        {
            throw new ArgumentOutOfRangeException(nameof(high), "High must be greater than or equal to every OHLC value.");
        }

        if (low > open || low > close || low > high)
        {
            throw new ArgumentOutOfRangeException(nameof(low), "Low must be less than or equal to every OHLC value.");
        }

        if (volume is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(volume));
        }

        Symbol = symbol.Trim().ToUpperInvariant();
        Timeframe = timeframe.Trim().ToUpperInvariant();
        Sequence = sequence;
        OpenTimeUtc = openTimeUtc;
        CloseTimeUtc = closeTimeUtc;
        Open = open;
        High = high;
        Low = low;
        Close = close;
        Volume = volume;
        DatasetVersion = datasetVersion;
    }

    public string Symbol { get; }
    public string Timeframe { get; }
    public long Sequence { get; }
    public DateTimeOffset OpenTimeUtc { get; }
    public DateTimeOffset CloseTimeUtc { get; }
    public decimal Open { get; }
    public decimal High { get; }
    public decimal Low { get; }
    public decimal Close { get; }
    public decimal? Volume { get; }
    public string? DatasetVersion { get; }

    private static void EnsureUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must have a UTC offset.", parameterName);
        }
    }
}
