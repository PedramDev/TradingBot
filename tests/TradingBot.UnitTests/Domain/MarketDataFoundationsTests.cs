using TradingBot.Domain;

namespace TradingBot.UnitTests.Domain;

public sealed class MarketDataFoundationsTests
{
    [Fact]
    public void Instrument_WhenIdentifiersAreValid_PreservesUnambiguousIdentity()
    {
        var instrument = new Instrument("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");

        Assert.Equal("BINANCE", instrument.Venue);
        Assert.Equal("BTCUSDT", instrument.Symbol);
        Assert.Equal("BTC", instrument.BaseAsset);
        Assert.Equal("USDT", instrument.QuoteAsset);
        Assert.Equal("SPOT", instrument.InstrumentType);
        Assert.Equal(new Instrument("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT"), instrument);
    }

    [Fact]
    public void Instrument_Equality_UsesVenueSymbolAndInstrumentTypeOnly()
    {
        var first = new Instrument("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");
        var metadataVariant = new Instrument("BINANCE", "BTCUSDT", "XBT", "USD", "SPOT");

        Assert.Equal(first, metadataVariant);
        Assert.Equal(first.GetHashCode(), metadataVariant.GetHashCode());
    }

    [Theory]
    [InlineData("", "BTCUSDT", "BTC", "USDT", "SPOT")]
    [InlineData("BINANCE", "btcusdt", "BTC", "USDT", "SPOT")]
    [InlineData("BINANCE", " BTCUSDT", "BTC", "USDT", "SPOT")]
    [InlineData("BINANCE", "BTC/USDT", "BTC", "USDT", "SPOT")]
    public void Instrument_WhenAnIdentifierIsInvalid_RejectsIt(
        string venue,
        string symbol,
        string baseAsset,
        string quoteAsset,
        string instrumentType)
    {
        Assert.Throws<ArgumentException>(
            () => new Instrument(venue, symbol, baseAsset, quoteAsset, instrumentType));
    }

    [Fact]
    public void Timeframe_ProvidesRequiredCanonicalDurations()
    {
        Assert.Equal(15, Timeframe.M15.Minutes);
        Assert.Equal(60, Timeframe.H1.Minutes);
        Assert.Equal(240, Timeframe.H4.Minutes);
        Assert.Equal(TimeSpan.FromHours(1), Timeframe.H1.Duration);
        Assert.Equal(Timeframe.H1, Timeframe.FromMinutes(60));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Timeframe_WhenMinutesAreNotPositive_RejectsThem(int minutes)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Timeframe.FromMinutes(minutes));
    }

    [Fact]
    public void Candle_WhenValuesAreValid_PreservesUtcHalfOpenIntervalAndProvenance()
    {
        var openTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var candle = CreateCandle(openTime, 100m, 105m, 95m, 102m, 12.5m);

        Assert.Equal(openTime, candle.OpenTimeUtc);
        Assert.Equal(openTime.AddMinutes(15), candle.CloseTimeUtc);
        Assert.Equal(100m, candle.Open);
        Assert.Equal(105m, candle.High);
        Assert.Equal(95m, candle.Low);
        Assert.Equal(102m, candle.Close);
        Assert.Equal(12.5m, candle.Volume);
        Assert.Equal(new DataProviderId("BINANCE"), candle.Provider);
        Assert.Equal("V1", candle.SourceVersion);
    }

    [Fact]
    public void Candle_WhenAllPricesAreEqual_AcceptsZeroRange()
    {
        var candle = CreateCandle(
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            100m,
            100m,
            100m,
            100m,
            0m);

        Assert.Equal(candle.High, candle.Low);
    }

    [Theory]
    [InlineData(100, 99, 95, 98, 1)]
    [InlineData(100, 105, 101, 102, 1)]
    [InlineData(100, 105, 95, 106, 1)]
    [InlineData(-1, 1, -2, 0, 1)]
    [InlineData(100, 105, 95, 102, -1)]
    public void Candle_WhenOhlcvIsInvalid_RejectsIt(
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        decimal volume)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CreateCandle(
                new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
                open,
                high,
                low,
                close,
                volume));
    }

    [Fact]
    public void Candle_WhenTimestampIsNotUtc_RejectsIt()
    {
        var openTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(1));

        Assert.Throws<ArgumentException>(() => CreateCandle(openTime, 100m, 105m, 95m, 102m, 1m));
    }

    [Fact]
    public void Candle_WhenDurationDoesNotMatchTimeframe_RejectsIt()
    {
        var openTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentException>(
            () => new Candle(
                TestInstrument,
                Timeframe.M15,
                openTime,
                openTime.AddMinutes(14),
                100m,
                105m,
                95m,
                102m,
                1m,
                new DataProviderId("BINANCE"),
                "V1"));
    }

    [Fact]
    public void Candle_WhenSourceVersionExceedsPersistenceLimit_RejectsIt()
    {
        var openTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentException>(
            () => new Candle(
                TestInstrument,
                Timeframe.M15,
                openTime,
                openTime.AddMinutes(15),
                100m,
                105m,
                95m,
                102m,
                1m,
                new DataProviderId("BINANCE"),
                new string('V', 129)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("binance")]
    [InlineData(" BINANCE")]
    public void DataProviderId_WhenInvalid_RejectsIt(string value)
    {
        Assert.Throws<ArgumentException>(() => new DataProviderId(value));
    }

    private static readonly Instrument TestInstrument =
        new("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");

    private static Candle CreateCandle(
        DateTimeOffset openTime,
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        decimal volume) =>
        new(
            TestInstrument,
            Timeframe.M15,
            openTime,
            openTime.AddMinutes(15),
            open,
            high,
            low,
            close,
            volume,
            new DataProviderId("BINANCE"),
            "V1");
}
