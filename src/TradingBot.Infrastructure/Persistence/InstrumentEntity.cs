using TradingBot.Domain;

namespace TradingBot.Infrastructure.Persistence;

public sealed class InstrumentEntity
{
    private InstrumentEntity()
    {
    }

    public Guid Id { get; private set; }

    public string Venue { get; private set; } = string.Empty;

    public string Symbol { get; private set; } = string.Empty;

    public string BaseAsset { get; private set; } = string.Empty;

    public string QuoteAsset { get; private set; } = string.Empty;

    public string InstrumentType { get; private set; } = string.Empty;

    public decimal? PriceTick { get; private set; }

    public decimal? QuantityStep { get; private set; }

    public bool Active { get; private set; } = true;

    public static InstrumentEntity FromDomain(Instrument instrument, Guid id)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Instrument id must not be empty.", nameof(id));
        }

        return new InstrumentEntity
        {
            Id = id,
            Venue = instrument.Venue,
            Symbol = instrument.Symbol,
            BaseAsset = instrument.BaseAsset,
            QuoteAsset = instrument.QuoteAsset,
            InstrumentType = instrument.InstrumentType,
        };
    }

    public bool HasIdentity(Instrument instrument)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        return string.Equals(Venue, instrument.Venue, StringComparison.Ordinal) &&
               string.Equals(Symbol, instrument.Symbol, StringComparison.Ordinal) &&
               string.Equals(InstrumentType, instrument.InstrumentType, StringComparison.Ordinal);
    }
}
