using TradingBot.Domain;

namespace TradingBot.Infrastructure.Persistence;

public sealed class CandleEntity
{
    private CandleEntity()
    {
    }

    public long Id { get; private set; }

    public Guid InstrumentId { get; private set; }

    public InstrumentEntity? Instrument { get; private set; }

    public int TimeframeMinutes { get; private set; }

    public DateTimeOffset OpenTimeUtc { get; private set; }

    public DateTimeOffset CloseTimeUtc { get; private set; }

    public decimal Open { get; private set; }

    public decimal High { get; private set; }

    public decimal Low { get; private set; }

    public decimal Close { get; private set; }

    public decimal Volume { get; private set; }

    public string Provider { get; private set; } = string.Empty;

    public string? SourceVersion { get; private set; }

    public DateTimeOffset IngestedAtUtc { get; private set; }

    public static CandleEntity FromDomain(Candle candle, InstrumentEntity instrument)
    {
        ArgumentNullException.ThrowIfNull(candle);
        ArgumentNullException.ThrowIfNull(instrument);
        if (!instrument.HasIdentity(candle.Instrument))
        {
            throw new ArgumentException(
                "The persistence instrument identity must match the candle instrument identity.",
                nameof(instrument));
        }

        return new CandleEntity
        {
            InstrumentId = instrument.Id,
            Instrument = instrument,
            TimeframeMinutes = candle.Timeframe.Minutes,
            OpenTimeUtc = candle.OpenTimeUtc,
            CloseTimeUtc = candle.CloseTimeUtc,
            Open = candle.Open,
            High = candle.High,
            Low = candle.Low,
            Close = candle.Close,
            Volume = candle.Volume,
            Provider = candle.Provider.Value,
            SourceVersion = candle.SourceVersion,
        };
    }
}
