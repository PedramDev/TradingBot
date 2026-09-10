using TradingBot.Domain;
using TradingBot.MarketData;

namespace TradingBot.UnitTests.MarketData;

public sealed class CandleQualityAndResamplingTests
{
    [Fact]
    public void Analyze_WhenCandlesContainQualityProblems_ReportsDuplicatesOrderAndEveryMissingInterval()
    {
        var candles = new[]
        {
            CreateCandle(0),
            CreateCandle(45),
            CreateCandle(15),
            CreateCandle(15),
        };
        var originalOrder = candles.Select(candle => candle.OpenTimeUtc).ToArray();

        var report = CandleQualityScanner.Analyze(candles);

        Assert.Single(report.Duplicates);
        Assert.Equal(Start.AddMinutes(15), report.Duplicates[0].OpenTimeUtc);
        Assert.Single(report.OutOfOrder);
        Assert.Equal(Start.AddMinutes(45), report.OutOfOrder[0].PreviousOpenTimeUtc);
        Assert.Equal(Start.AddMinutes(15), report.OutOfOrder[0].CurrentOpenTimeUtc);
        Assert.Single(report.MissingIntervals);
        Assert.Equal(Start.AddMinutes(30), report.MissingIntervals[0].ExpectedOpenTimeUtc);
        Assert.Equal(originalOrder, candles.Select(candle => candle.OpenTimeUtc));
    }

    [Fact]
    public void Analyze_WhenInputIsEmpty_ReturnsNoIssues()
    {
        var report = CandleQualityScanner.Analyze([]);

        Assert.False(report.HasIssues);
    }

    [Fact]
    public void Analyze_WhenStreamsAreMixed_RejectsAmbiguousInput()
    {
        var otherInstrument = new Instrument("BINANCE", "ETHUSDT", "ETH", "USDT", "SPOT");
        var mixed = new[]
        {
            CreateCandle(0),
            CreateCandle(15, instrument: otherInstrument),
        };

        Assert.Throws<ArgumentException>(() => CandleQualityScanner.Analyze(mixed));
    }

    [Fact]
    public void Resample_WhenFourClosedM15CandlesFillAnH1Bucket_AggregatesOhlcv()
    {
        var candles = new[]
        {
            CreateCandle(0, 100m, 104m, 99m, 102m, 1m),
            CreateCandle(15, 102m, 106m, 101m, 105m, 2m),
            CreateCandle(30, 105m, 107m, 98m, 100m, 3m),
            CreateCandle(45, 100m, 103m, 97m, 101m, 4m),
        };

        var result = CandleResampler.Resample(candles, Timeframe.H1);

        var candle = Assert.Single(result);
        Assert.Equal(Start, candle.OpenTimeUtc);
        Assert.Equal(Start.AddHours(1), candle.CloseTimeUtc);
        Assert.Equal(100m, candle.Open);
        Assert.Equal(107m, candle.High);
        Assert.Equal(97m, candle.Low);
        Assert.Equal(101m, candle.Close);
        Assert.Equal(10m, candle.Volume);
        Assert.Equal(Timeframe.H1, candle.Timeframe);
        Assert.Equal("V1", candle.SourceVersion);
    }

    [Fact]
    public void Resample_DoesNotExposeH1CandleBeforeFourthM15CandleCloses()
    {
        var candles = new[] { CreateCandle(0), CreateCandle(15), CreateCandle(30), CreateCandle(45) };

        for (var knownCount = 0; knownCount < 4; knownCount++)
        {
            Assert.Empty(CandleResampler.Resample(candles[..knownCount], Timeframe.H1));
        }

        var completed = Assert.Single(CandleResampler.Resample(candles, Timeframe.H1));
        Assert.Equal(candles[^1].CloseTimeUtc, completed.CloseTimeUtc);
    }

    [Fact]
    public void Resample_WhenRerunWithSameInput_IsDeterministic()
    {
        var candles = new[] { CreateCandle(0), CreateCandle(15), CreateCandle(30), CreateCandle(45) };

        var first = CandleResampler.Resample(candles, Timeframe.H1);
        var second = CandleResampler.Resample(candles, Timeframe.H1);

        Assert.Equal(first, second);
    }

    [Fact]
    public void Resample_WhenFirstOrLastBucketIsIncomplete_OmitsIncompleteBuckets()
    {
        var candles = new[]
        {
            CreateCandle(15),
            CreateCandle(30),
            CreateCandle(45),
            CreateCandle(60),
            CreateCandle(75),
        };

        Assert.Empty(CandleResampler.Resample(candles, Timeframe.H1));
    }

    [Fact]
    public void Resample_WhenSourceHasGap_RejectsStreamInsteadOfGuessing()
    {
        var candles = new[] { CreateCandle(0), CreateCandle(15), CreateCandle(45) };

        Assert.Throws<InvalidOperationException>(() => CandleResampler.Resample(candles, Timeframe.H1));
    }

    [Fact]
    public void Resample_WhenSourceIsOutOfOrder_RejectsStreamInsteadOfReordering()
    {
        var candles = new[] { CreateCandle(15), CreateCandle(0), CreateCandle(30), CreateCandle(45) };

        Assert.Throws<InvalidOperationException>(() => CandleResampler.Resample(candles, Timeframe.H1));
    }

    [Fact]
    public void Resample_WhenSourceContainsDuplicate_RejectsStream()
    {
        var candles = new[] { CreateCandle(0), CreateCandle(15), CreateCandle(15), CreateCandle(30) };

        Assert.Throws<InvalidOperationException>(() => CandleResampler.Resample(candles, Timeframe.H1));
    }

    [Theory]
    [InlineData(40, 60)]
    [InlineData(60, 15)]
    [InlineData(15, 15)]
    public void Resample_WhenTimeframesAreIncompatible_RejectsThem(int sourceMinutes, int targetMinutes)
    {
        var candle = CreateCandle(0, timeframe: Timeframe.FromMinutes(sourceMinutes));

        Assert.Throws<ArgumentException>(
            () => CandleResampler.Resample([candle], Timeframe.FromMinutes(targetMinutes)));
    }

    [Fact]
    public void Resample_WhenSourceCandleIsMisaligned_RejectsIt()
    {
        var candle = CreateCandle(5);

        Assert.Throws<InvalidOperationException>(() => CandleResampler.Resample([candle], Timeframe.H1));
    }

    [Fact]
    public void Resample_WhenSourceVersionsDiffer_RejectsMixedProvenance()
    {
        var first = CreateCandle(0);
        var second = new Candle(
            first.Instrument,
            first.Timeframe,
            Start.AddMinutes(15),
            Start.AddMinutes(30),
            100m,
            105m,
            95m,
            102m,
            1m,
            first.Provider,
            "V2");

        Assert.Throws<InvalidOperationException>(
            () => CandleResampler.Resample([first, second], Timeframe.H1));
    }

    [Fact]
    public void MarketDataRequest_WhenTimeRangeIsNotUtcOrIsEmpty_RejectsIt()
    {
        var local = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(1));

        Assert.Throws<ArgumentException>(() => new MarketDataRequest(Instrument, Timeframe.M15, local, local.AddHours(1)));
        Assert.Throws<ArgumentException>(() => new MarketDataRequest(Instrument, Timeframe.M15, Start, Start));
    }

    private static readonly DateTimeOffset Start =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Instrument Instrument =
        new("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");

    private static Candle CreateCandle(
        int openMinute,
        decimal open = 100m,
        decimal high = 105m,
        decimal low = 95m,
        decimal close = 102m,
        decimal volume = 1m,
        Timeframe? timeframe = null,
        Instrument? instrument = null)
    {
        var actualTimeframe = timeframe ?? Timeframe.M15;
        var openTime = Start.AddMinutes(openMinute);
        return new Candle(
            instrument ?? Instrument,
            actualTimeframe,
            openTime,
            openTime.Add(actualTimeframe.Duration),
            open,
            high,
            low,
            close,
            volume,
            new DataProviderId("BINANCE"),
            "V1");
    }
}
