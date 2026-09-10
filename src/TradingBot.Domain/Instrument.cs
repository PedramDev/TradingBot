namespace TradingBot.Domain;

public sealed class Instrument : IEquatable<Instrument>
{
    public Instrument(
        string venue,
        string symbol,
        string baseAsset,
        string quoteAsset,
        string instrumentType)
    {
        Venue = Identifier.RequireValid(venue, nameof(venue));
        Symbol = Identifier.RequireValid(symbol, nameof(symbol));
        BaseAsset = Identifier.RequireValid(baseAsset, nameof(baseAsset));
        QuoteAsset = Identifier.RequireValid(quoteAsset, nameof(quoteAsset));
        InstrumentType = Identifier.RequireValid(instrumentType, nameof(instrumentType));
    }

    public string Venue { get; }

    public string Symbol { get; }

    public string BaseAsset { get; }

    public string QuoteAsset { get; }

    public string InstrumentType { get; }

    public bool Equals(Instrument? other) =>
        other is not null &&
        string.Equals(Venue, other.Venue, StringComparison.Ordinal) &&
        string.Equals(Symbol, other.Symbol, StringComparison.Ordinal) &&
        string.Equals(InstrumentType, other.InstrumentType, StringComparison.Ordinal);

    public override bool Equals(object? obj) => Equals(obj as Instrument);

    public override int GetHashCode() => HashCode.Combine(
        StringComparer.Ordinal.GetHashCode(Venue),
        StringComparer.Ordinal.GetHashCode(Symbol),
        StringComparer.Ordinal.GetHashCode(InstrumentType));

    public static bool operator ==(Instrument? left, Instrument? right) =>
        Equals(left, right);

    public static bool operator !=(Instrument? left, Instrument? right) =>
        !Equals(left, right);
}
