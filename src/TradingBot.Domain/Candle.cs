namespace TradingBot.Domain;

/// <summary>
/// An immutable OHLCV candle covering the half-open UTC interval
/// [<see cref="OpenTimeUtc"/>, <see cref="CloseTimeUtc"/>).
/// </summary>
public sealed record Candle
{
    public Candle(
        Instrument instrument,
        Timeframe timeframe,
        DateTimeOffset openTimeUtc,
        DateTimeOffset closeTimeUtc,
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        decimal volume,
        DataProviderId provider,
        string? sourceVersion = null)
    {
        ArgumentNullException.ThrowIfNull(instrument);

        if (timeframe.Minutes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(timeframe));
        }

        if (openTimeUtc.Offset != TimeSpan.Zero || closeTimeUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Candle timestamps must have UTC offset zero.");
        }

        if (closeTimeUtc - openTimeUtc != timeframe.Duration)
        {
            throw new ArgumentException("Candle duration must equal its timeframe duration.");
        }

        if (open < 0m || high < 0m || low < 0m || close < 0m || volume < 0m ||
            high < low || high < open || high < close || low > open || low > close)
        {
            throw new ArgumentOutOfRangeException(
                nameof(high),
                "OHLC prices and volume must be non-negative and satisfy candle price bounds.");
        }

        if (string.IsNullOrWhiteSpace(provider.Value))
        {
            throw new ArgumentException("Provider must be initialized.", nameof(provider));
        }

        if (sourceVersion is not null &&
            (sourceVersion.Length is 0 or > 128 ||
             !string.Equals(sourceVersion, sourceVersion.Trim(), StringComparison.Ordinal)))
        {
            throw new ArgumentException(
                "Source version must be absent or a trimmed value containing 1-128 characters.",
                nameof(sourceVersion));
        }

        Instrument = instrument;
        Timeframe = timeframe;
        OpenTimeUtc = openTimeUtc;
        CloseTimeUtc = closeTimeUtc;
        Open = open;
        High = high;
        Low = low;
        Close = close;
        Volume = volume;
        Provider = provider;
        SourceVersion = sourceVersion;
    }

    public Instrument Instrument { get; }

    public Timeframe Timeframe { get; }

    public DateTimeOffset OpenTimeUtc { get; }

    public DateTimeOffset CloseTimeUtc { get; }

    public decimal Open { get; }

    public decimal High { get; }

    public decimal Low { get; }

    public decimal Close { get; }

    public decimal Volume { get; }

    public DataProviderId Provider { get; }

    public string? SourceVersion { get; }
}
