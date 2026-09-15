using System.Text.Json;
using Research.Application.MarketData;
using Research.Domain.Foundation;
using Research.Domain.MarketData;

namespace Research.Application.Experiments;

public sealed record R5DatasetExpectedIdentity(
    Guid DatasetDefinitionId,
    Guid SourceId,
    string Name,
    string Version,
    string Symbol,
    string Timeframe,
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    long CandleCount,
    string HashAlgorithm,
    string ContentHash,
    string SourceName,
    string SourceType,
    string SourceReference,
    string SourceRevision,
    string SourceHashAlgorithm,
    string SourceContentHash,
    TimeSpan CandleInterval);

public sealed record R5DatasetIntegrityResult(
    bool Passed,
    IReadOnlyList<string> Failures,
    int CandleCount,
    DateTimeOffset? FirstOpenTimeUtc,
    DateTimeOffset? LastOpenTimeUtc,
    int DuplicateCount,
    int GapCount,
    int InvalidOhlcCount,
    int InvalidIntervalCount,
    bool SequenceIsContiguous,
    bool ContentHashReproduced,
    bool ManifestMatches,
    bool SourceProvenanceMatches);

public static class R5DatasetIntegrityValidator
{
    public static R5DatasetIntegrityResult Validate(
        DatasetDefinition dataset,
        ResearchSource source,
        IReadOnlyList<ResearchCandle> candles,
        R5DatasetExpectedIdentity expected)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(candles);
        ArgumentNullException.ThrowIfNull(expected);

        var failures = new List<string>();
        var datasetIdentityMatches =
            dataset.DatasetDefinitionId == expected.DatasetDefinitionId &&
            dataset.SourceId == expected.SourceId &&
            dataset.Name == expected.Name &&
            dataset.Version == expected.Version &&
            dataset.Symbol == expected.Symbol &&
            dataset.Timeframe == expected.Timeframe &&
            dataset.FromUtc == expected.FromUtc &&
            dataset.ToUtc == expected.ToUtc &&
            dataset.CandleCount == expected.CandleCount &&
            dataset.HashAlgorithm == expected.HashAlgorithm &&
            dataset.ContentHash == expected.ContentHash;
        if (!datasetIdentityMatches) failures.Add("dataset-identity");

        var sourceProvenanceMatches =
            source.SourceId == expected.SourceId &&
            source.Name == expected.SourceName &&
            source.SourceType == expected.SourceType &&
            source.Reference == expected.SourceReference &&
            source.Revision == expected.SourceRevision &&
            source.HashAlgorithm == expected.SourceHashAlgorithm &&
            source.ContentHash == expected.SourceContentHash;
        if (!sourceProvenanceMatches) failures.Add("source-provenance");

        if (candles.Count != expected.CandleCount || candles.Count != dataset.CandleCount)
        {
            failures.Add("candle-count");
        }

        if (candles.Count == 0 || candles[0].OpenTimeUtc != expected.FromUtc) failures.Add("first-open");
        if (candles.Count == 0 || candles[^1].CloseTimeUtc != expected.ToUtc) failures.Add("last-close");
        var duplicateCount = candles.GroupBy(item => item.OpenTimeUtc).Count(group => group.Count() > 1);
        var gapCount = candles.Zip(candles.Skip(1), (left, right) => left.CloseTimeUtc == right.OpenTimeUtc ? 0 : 1).Sum();
        var invalidOhlcCount = candles.Count(item =>
            item.High < item.Low || item.High < item.Open || item.High < item.Close ||
            item.Low > item.Open || item.Low > item.Close);
        var invalidIntervalCount = candles.Count(item => item.CloseTimeUtc - item.OpenTimeUtc != expected.CandleInterval);
        var sequenceIsContiguous = candles.Select((item, index) => item.Sequence == index).All(value => value);
        var canonicalHash = BinanceArchiveDatasetBuilder.ComputeCanonicalContentHash(candles);
        if (duplicateCount != 0) failures.Add("duplicates");
        if (gapCount != 0) failures.Add("gaps");
        if (invalidOhlcCount != 0) failures.Add("ohlc");
        if (invalidIntervalCount != 0) failures.Add("interval-duration");
        if (!sequenceIsContiguous) failures.Add("sequence");
        if (canonicalHash != expected.ContentHash || canonicalHash != dataset.ContentHash) failures.Add("content-hash");

        var manifestMatches = ManifestMatches(dataset);
        if (!manifestMatches) failures.Add("manifest");

        return new R5DatasetIntegrityResult(
            failures.Count == 0,
            failures,
            candles.Count,
            candles.Count == 0 ? null : candles[0].OpenTimeUtc,
            candles.Count == 0 ? null : candles[^1].OpenTimeUtc,
            duplicateCount,
            gapCount,
            invalidOhlcCount,
            invalidIntervalCount,
            sequenceIsContiguous,
            canonicalHash == expected.ContentHash && canonicalHash == dataset.ContentHash,
            manifestMatches,
            sourceProvenanceMatches);
    }

    private static bool ManifestMatches(DatasetDefinition dataset)
    {
        try
        {
            using var manifest = JsonDocument.Parse(dataset.CanonicalManifestJson);
            var root = manifest.RootElement;
            return root.GetProperty("contentHash").GetString() == dataset.ContentHash &&
                   root.GetProperty("candleCount").GetInt32() == dataset.CandleCount &&
                   root.GetProperty("symbol").GetString() == dataset.Symbol &&
                   root.GetProperty("timeframe").GetString() == dataset.Timeframe;
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return false;
        }
    }
}
