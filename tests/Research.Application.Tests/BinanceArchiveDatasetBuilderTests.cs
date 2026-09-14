using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Research.Application.MarketData;

namespace Research.Application.Tests;

public sealed class BinanceArchiveDatasetBuilderTests
{
    [Fact]
    public void Build_WhenArchiveIsValid_ParsesMicrosecondsAndProducesCanonicalDataset()
    {
        const string archivePath = "data/spot/monthly/klines/XAUTUSDT/15m/XAUTUSDT-15m-2026-06.zip";
        const string csvName = "XAUTUSDT-15m-2026-06.csv";
        const string csv =
            "1780272000000000,4523.33000000,4527.67000000,4521.01000000,4522.52000000,15.20060000,1780272899999999,68773.68448900,311,9.22380000,41726.52676600,0\n" +
            "1780272900000000,4522.53000000,4526.10000000,4521.33000000,4525.98000000,8.22420000,1780273799999999,37196.52168200,209,6.29320000,28461.40437300,0\n";
        var zip = CreateZip(csvName, csv);
        var checksum = Convert.ToHexStringLower(SHA256.HashData(zip));
        var specification = new DatasetImportSpecification(
            "Binance", "Spot", "XAUTUSDT", "M15", "15m",
            new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 6, 1, 0, 30, 0, TimeSpan.Zero),
            2,
            [archivePath]);
        var acceptedAtUtc = new DateTimeOffset(2026, 9, 14, 12, 0, 0, TimeSpan.Zero);

        var result = BinanceArchiveDatasetBuilder.Build(
            specification,
            [new BinanceArchiveObject(archivePath, $"{checksum}  XAUTUSDT-15m-2026-06.zip", zip)],
            acceptedAtUtc);

        Assert.Equal(2, result.Candles.Count);
        Assert.Equal(0, result.Candles[0].Sequence);
        Assert.Equal(specification.FromUtc, result.Candles[0].OpenTimeUtc);
        Assert.Equal(specification.FromUtc.AddMinutes(15), result.Candles[0].CloseTimeUtc);
        Assert.Equal(4523.33000000m, result.Candles[0].Open);
        Assert.Equal("M15", result.Candles[0].Timeframe);
        Assert.Equal(result.DatasetDefinition.Version, result.Candles[0].DatasetVersion);
        Assert.Equal(64, result.DatasetDefinition.ContentHash.Length);
        Assert.Matches("^[0-9a-f]{64}$", result.DatasetDefinition.ContentHash);
        Assert.Contains("\"timestampUnit\":\"microseconds\"", result.DatasetDefinition.CanonicalManifestJson, StringComparison.Ordinal);
        Assert.Contains(checksum, result.DatasetDefinition.CanonicalManifestJson, StringComparison.Ordinal);
        Assert.Equal(acceptedAtUtc, result.DatasetDefinition.CreatedAtUtc);
        Assert.Equal(acceptedAtUtc, result.Source.RetrievedAtUtc);
        Assert.Equal(0, result.Validation.DuplicateCount);
        Assert.Equal(0, result.Validation.GapCount);
        Assert.Equal(0, result.Validation.InvalidOhlcCount);
        Assert.True(result.Validation.SequenceIsContiguous);
        Assert.True(result.Validation.ContentHashReproduced);
    }

    [Fact]
    public void Build_WhenCsvLineExceedsBoundedLimit_RejectsArchive()
    {
        const string archivePath = "data/spot/monthly/klines/XAUTUSDT/15m/XAUTUSDT-15m-2026-06.zip";
        var zip = CreateZip("XAUTUSDT-15m-2026-06.csv", new string('x', BinanceArchiveDatasetBuilder.MaxCsvLineCharacters + 1));
        var specification = CreateSpecification(archivePath, expectedCandleCount: 1);

        var exception = Assert.Throws<InvalidDataException>(() => BinanceArchiveDatasetBuilder.Build(
            specification,
            [new BinanceArchiveObject(archivePath, $"{Checksum(zip)}  XAUTUSDT-15m-2026-06.zip", zip)],
            AcceptedAtUtc));

        Assert.Contains("maximum CSV line length", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_WhenArchiveExceedsBoundedRowLimit_RejectsBeforeParsingRows()
    {
        const string archivePath = "data/spot/monthly/klines/XAUTUSDT/15m/XAUTUSDT-15m-2026-06.zip";
        var csv = string.Concat(Enumerable.Repeat(
            "1780272000000000,1,2,0.5,1.5,1,1780272899999999,1,1,1,1,0\n",
            BinanceArchiveDatasetBuilder.MaxRowsPerArchive + 1));
        var zip = CreateZip("XAUTUSDT-15m-2026-06.csv", csv);
        var specification = CreateSpecification(archivePath, expectedCandleCount: 1);

        var exception = Assert.Throws<InvalidDataException>(() => BinanceArchiveDatasetBuilder.Build(
            specification,
            [new BinanceArchiveObject(archivePath, $"{Checksum(zip)}  XAUTUSDT-15m-2026-06.zip", zip)],
            AcceptedAtUtc));

        Assert.Contains("maximum row count", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_WhenCompressedArchiveExceedsBoundedLimit_RejectsBeforeOpeningZip()
    {
        const string archivePath = "data/spot/monthly/klines/XAUTUSDT/15m/XAUTUSDT-15m-2026-06.zip";
        var zip = new byte[BinanceArchiveDatasetBuilder.MaxCompressedArchiveBytes + 1];
        var specification = CreateSpecification(archivePath, expectedCandleCount: 1);

        var exception = Assert.Throws<InvalidDataException>(() => BinanceArchiveDatasetBuilder.Build(
            specification,
            [new BinanceArchiveObject(archivePath, $"{Checksum(zip)}  XAUTUSDT-15m-2026-06.zip", zip)],
            AcceptedAtUtc));

        Assert.Contains("compressed archive size", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_WhenDecompressedCsvExceedsBoundedLimit_RejectsArchive()
    {
        const string archivePath = "data/spot/monthly/klines/XAUTUSDT/15m/XAUTUSDT-15m-2026-06.zip";
        var oversizedUnusedField = new string('x', 3_500);
        var row = $"1780272000000000,1,2,0.5,1.5,1,1780272899999999,{oversizedUnusedField},1,1,1,0\n";
        var csv = string.Concat(Enumerable.Repeat(row, 5_000));
        var zip = CreateZip("XAUTUSDT-15m-2026-06.csv", csv);
        var specification = CreateSpecification(archivePath, expectedCandleCount: 1);

        var exception = Assert.Throws<InvalidDataException>(() => BinanceArchiveDatasetBuilder.Build(
            specification,
            [new BinanceArchiveObject(archivePath, $"{Checksum(zip)}  XAUTUSDT-15m-2026-06.zip", zip)],
            AcceptedAtUtc));

        Assert.Contains("decompressed size", exception.Message, StringComparison.Ordinal);
    }

    private static DatasetImportSpecification CreateSpecification(string archivePath, int expectedCandleCount) =>
        new(
            "Binance", "Spot", "XAUTUSDT", "M15", "15m",
            new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 6, 1, 0, 15, 0, TimeSpan.Zero),
            expectedCandleCount,
            [archivePath]);

    private static string Checksum(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));

    private static readonly DateTimeOffset AcceptedAtUtc =
        new(2026, 9, 14, 12, 0, 0, TimeSpan.Zero);

    private static byte[] CreateZip(string entryName, string content)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry(entryName, CompressionLevel.NoCompression);
            using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
            writer.Write(content);
        }

        return output.ToArray();
    }
}
