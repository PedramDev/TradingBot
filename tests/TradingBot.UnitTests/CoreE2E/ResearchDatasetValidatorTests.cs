using TradingBot.CoreE2E;
using TradingBot.Domain;

namespace TradingBot.UnitTests.CoreE2E;

public sealed class ResearchDatasetValidatorTests
{
    private static readonly Instrument Instrument = new("BINANCE", "XAUTUSDT", "XAUT", "USDT", "SPOT");
    private static readonly DataProviderId Provider = new("BINANCE_PUBLIC_DATA");
    private static readonly DateTimeOffset FromUtc = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ValidateMetadata_WhenEveryApprovedFieldMatches_Accepts()
    {
        var expected = DatasetIdentity(candleCount: 2, contentHash: new string('a', 64));
        var actual = Definition(expected);

        ResearchDatasetValidator.ValidateMetadata(expected, actual);
    }

    [Theory]
    [InlineData("id")]
    [InlineData("version")]
    [InlineData("symbol")]
    [InlineData("timeframe")]
    [InlineData("from")]
    [InlineData("to")]
    [InlineData("count")]
    [InlineData("algorithm")]
    [InlineData("hash")]
    [InlineData("canonical_manifest")]
    public void ValidateMetadata_WhenAnyApprovedFieldDiffers_FailsClosed(string field)
    {
        var expected = DatasetIdentity(candleCount: 2, contentHash: new string('a', 64));
        var actual = Definition(expected) with
        {
            DatasetDefinitionId = field == "id" ? Guid.NewGuid() : expected.DatasetDefinitionId,
            Version = field == "version" ? "OTHER" : expected.DatasetVersion,
            Symbol = field == "symbol" ? "OTHER" : expected.Symbol,
            Timeframe = field == "timeframe" ? "H1" : expected.Timeframe.ToString(),
            FromUtc = field == "from" ? expected.FromUtc.AddMinutes(15) : expected.FromUtc,
            ToUtc = field == "to" ? expected.ToUtc.AddMinutes(15) : expected.ToUtc,
            CandleCount = field == "count" ? expected.CandleCount + 1 : expected.CandleCount,
            HashAlgorithm = field == "algorithm" ? "OTHER" : expected.HashAlgorithm,
            ContentHash = field == "hash" ? new string('b', 64) : expected.ContentHash,
            CanonicalManifestJson = field == "canonical_manifest" ? "{}" : Definition(expected).CanonicalManifestJson,
        };

        Assert.Throws<InvalidDataException>(() =>
            ResearchDatasetValidator.ValidateMetadata(expected, actual));
    }

    [Fact]
    public void Translate_WhenRowsAreCanonical_ReturnsApprovedCoreCandlesAndHash()
    {
        var rows = Rows();
        var expected = DatasetIdentity(rows.Count, CanonicalResearchCandleHash.Compute(rows));

        var result = ResearchDatasetValidator.Translate(
            expected,
            Instrument,
            Provider,
            rows,
            Definition(expected));

        Assert.Equal(2, result.Candles.Count);
        Assert.All(result.Candles, candle =>
        {
            Assert.Same(Instrument, candle.Instrument);
            Assert.Equal(Provider, candle.Provider);
            Assert.Equal(expected.DatasetVersion, candle.SourceVersion);
            Assert.Equal(Timeframe.M15, candle.Timeframe);
        });
    }

    [Theory]
    [InlineData("sequence")]
    [InlineData("open")]
    [InlineData("close")]
    [InlineData("symbol")]
    [InlineData("timeframe")]
    [InlineData("version")]
    [InlineData("volume")]
    public void Translate_WhenAnyCanonicalRowInvariantDiffers_FailsClosed(string field)
    {
        var rows = Rows().ToArray();
        rows[1] = rows[1] with
        {
            Sequence = field == "sequence" ? 3 : rows[1].Sequence,
            OpenTimeUtc = field == "open" ? rows[1].OpenTimeUtc.AddMinutes(1) : rows[1].OpenTimeUtc,
            CloseTimeUtc = field == "close" ? rows[1].CloseTimeUtc.AddMinutes(1) : rows[1].CloseTimeUtc,
            Symbol = field == "symbol" ? "OTHER" : rows[1].Symbol,
            Timeframe = field == "timeframe" ? "H1" : rows[1].Timeframe,
            DatasetVersion = field == "version" ? "OTHER" : rows[1].DatasetVersion,
            Volume = field == "volume" ? null : rows[1].Volume,
        };
        var expected = DatasetIdentity(rows.Length, CanonicalResearchCandleHash.Compute(Rows()));

        Assert.Throws<InvalidDataException>(() =>
            ResearchDatasetValidator.Translate(
                expected,
                Instrument,
                Provider,
                rows,
                Definition(expected)));
    }

    [Fact]
    public void Translate_WhenReproducedHashDiffers_FailsClosed()
    {
        var rows = Rows();
        var expected = DatasetIdentity(rows.Count, new string('0', 64));

        Assert.Throws<InvalidDataException>(() =>
            ResearchDatasetValidator.Translate(
                expected,
                Instrument,
                Provider,
                rows,
                Definition(expected)));
    }

    [Fact]
    public void Translate_WhenDefinitionContradictsExpected_FailsClosed()
    {
        var rows = Rows();
        var expected = DatasetIdentity(rows.Count, CanonicalResearchCandleHash.Compute(rows));
        var contradictory = Definition(expected) with { Symbol = "OTHER" };

        Assert.Throws<InvalidDataException>(() =>
            ResearchDatasetValidator.Translate(expected, Instrument, Provider, rows, contradictory));
    }

    private static ApprovedDatasetIdentity DatasetIdentity(long candleCount, string contentHash) => new(
        Guid.Parse("de0166dd-a807-5ac6-bb96-836c156ced3e"),
        "binance-spot-xautusdt-15m-20260601-20260901-v1",
        "XAUTUSDT",
        Timeframe.M15,
        FromUtc,
        FromUtc.AddMinutes(30),
        candleCount,
        "SHA-256",
        contentHash);

    private static ResearchDatasetDefinition Definition(ApprovedDatasetIdentity expected) => new(
        expected.DatasetDefinitionId,
        expected.DatasetVersion,
        expected.Symbol,
        expected.Timeframe.ToString(),
        expected.FromUtc,
        expected.ToUtc,
        expected.CandleCount,
        expected.HashAlgorithm,
        expected.ContentHash,
        $$"""
        {
          "fromUtc":"{{expected.FromUtc:yyyy-MM-dd'T'HH:mm:ss'Z'}}",
          "toUtc":"{{expected.ToUtc:yyyy-MM-dd'T'HH:mm:ss'Z'}}",
          "symbol":"{{expected.Symbol}}",
          "timeframe":"{{expected.Timeframe}}",
          "candleCount":{{expected.CandleCount}},
          "contentHash":"{{expected.ContentHash}}",
          "hashAlgorithm":"{{expected.HashAlgorithm}}",
          "contentRow":"Sequence,OpenTimeUnixMicroseconds,CloseTimeUnixMicroseconds,Open,High,Low,Close,Volume",
          "decimalRule":"invariant base-10 normalized without insignificant trailing zeros; no floating-point conversion",
          "sequenceRule":"zero-based contiguous after complete validation",
          "timestampUnit":"microseconds",
          "candleOrdering":"OpenTimeUtc ascending",
          "contentEncoding":"UTF-8 without BOM; LF line endings",
          "canonicalizationVersion":"R5.CANDLE_CANONICAL.V1",
          "canonicalCloseTimeSemantics":"exclusive interval end"
        }
        """);

    private static IReadOnlyList<ResearchCandleRow> Rows() =>
    [
        new(
            "binance-spot-xautusdt-15m-20260601-20260901-v1",
            "XAUTUSDT",
            "M15",
            0,
            FromUtc,
            FromUtc.AddMinutes(15),
            10m,
            12m,
            9m,
            11m,
            100m),
        new(
            "binance-spot-xautusdt-15m-20260601-20260901-v1",
            "XAUTUSDT",
            "M15",
            1,
            FromUtc.AddMinutes(15),
            FromUtc.AddMinutes(30),
            11m,
            13m,
            10m,
            12m,
            101m),
    ];
}
