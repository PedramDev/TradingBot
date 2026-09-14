using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Research.Domain.Foundation;
using Research.Domain.MarketData;

namespace Research.Application.MarketData;

public sealed record DatasetImportSpecification(
    string Venue,
    string MarketType,
    string Symbol,
    string Timeframe,
    string ProviderInterval,
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    int ExpectedCandleCount,
    IReadOnlyList<string> ArchivePaths);

public sealed record BinanceArchiveObject(string Path, string PublishedChecksum, byte[] ZipContent);

public sealed record AcceptedResearchDataset(
    ResearchSource Source,
    DatasetDefinition DatasetDefinition,
    IReadOnlyList<ResearchCandle> Candles,
    DatasetValidationSummary Validation);

public sealed record DatasetValidationSummary(
    int DuplicateCount,
    int GapCount,
    int InvalidOhlcCount,
    bool SequenceIsContiguous,
    bool ContentHashReproduced);

public static class BinanceArchiveDatasetBuilder
{
    public const string ImporterVersion = "R5.BINANCE_ARCHIVE_IMPORTER.V1";
    public const string CanonicalizationVersion = "R5.CANDLE_CANONICAL.V1";
    public const string SourceName = "Binance Public Data Archive / data.binance.vision";
    public const int MaxCompressedArchiveBytes = 32 * 1024 * 1024;
    public const int MaxDecompressedArchiveBytes = 16 * 1024 * 1024;
    public const int MaxCsvLineCharacters = 4 * 1024;
    public const int MaxRowsPerArchive = 10_000;
    public const int MaxTotalRows = 10_000;
    private const string SourceBaseUri = "https://data.binance.vision/";
    private static readonly TimeSpan CandleDuration = TimeSpan.FromMinutes(15);

    public static AcceptedResearchDataset Build(
        DatasetImportSpecification specification,
        IReadOnlyList<BinanceArchiveObject> archives,
        DateTimeOffset acceptedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentNullException.ThrowIfNull(archives);
        EnsureSpecification(specification, acceptedAtUtc);

        if (archives.Count != specification.ArchivePaths.Count)
        {
            throw new InvalidDataException("Every approved archive must be supplied exactly once.");
        }

        var archiveChecksums = new List<ArchiveChecksum>(archives.Count);
        var parsed = new List<ParsedCandle>();
        for (var index = 0; index < specification.ArchivePaths.Count; index++)
        {
            var expectedPath = specification.ArchivePaths[index];
            var archive = archives[index];
            if (!StringComparer.Ordinal.Equals(expectedPath, archive.Path))
            {
                throw new InvalidDataException($"Unexpected archive path '{archive.Path}'; expected '{expectedPath}'.");
            }

            var checksum = VerifyChecksum(archive);
            archiveChecksums.Add(new ArchiveChecksum(archive.Path, checksum));
            ParseArchive(archive, parsed);
        }

        var selected = parsed
            .Where(item => item.OpenTimeUtc >= specification.FromUtc && item.OpenTimeUtc < specification.ToUtc)
            .OrderBy(item => item.OpenTimeUtc)
            .ToArray();
        ValidateCompleteSeries(specification, selected);

        var datasetVersion = CreateDatasetVersion(specification);
        var candles = selected.Select((item, index) => new ResearchCandle(
                specification.Symbol,
                specification.Timeframe,
                index,
                item.OpenTimeUtc,
                item.OpenTimeUtc.Add(CandleDuration),
                item.Open,
                item.High,
                item.Low,
                item.Close,
                item.Volume,
                datasetVersion))
            .ToArray();
        var contentHash = ComputeCanonicalContentHash(candles);
        var sourceIdentityJson = JsonSerializer.Serialize(new
        {
            source = SourceName,
            archiveType = "Spot monthly klines",
            archives = archiveChecksums.Select(item => new { path = item.Path, sha256 = item.Checksum }).ToArray()
        });
        var sourceContentHash = Sha256(sourceIdentityJson);
        var sourceId = DeterministicGuid($"research-source|{sourceContentHash}");
        var datasetId = DeterministicGuid($"research-dataset|{datasetVersion}|{contentHash}");
        var manifest = JsonSerializer.Serialize(new
        {
            canonicalizationVersion = CanonicalizationVersion,
            importerVersion = ImporterVersion,
            source = SourceName,
            sourceBaseUri = SourceBaseUri,
            archiveType = "Spot monthly klines",
            venue = specification.Venue,
            marketType = specification.MarketType,
            symbol = specification.Symbol,
            timeframe = specification.Timeframe,
            providerInterval = specification.ProviderInterval,
            fromUtc = FormatUtc(specification.FromUtc),
            toUtc = FormatUtc(specification.ToUtc),
            endSemantics = "exclusive",
            timestampUnit = "microseconds",
            providerCloseTimeSemantics = "inclusive final microsecond",
            canonicalCloseTimeSemantics = "exclusive interval end",
            candleOrdering = "OpenTimeUtc ascending",
            sequenceRule = "zero-based contiguous after complete validation",
            decimalRule = "invariant base-10 normalized without insignificant trailing zeros; no floating-point conversion",
            contentEncoding = "UTF-8 without BOM; LF line endings",
            contentRow = "Sequence,OpenTimeUnixMicroseconds,CloseTimeUnixMicroseconds,Open,High,Low,Close,Volume",
            archives = archiveChecksums.Select(item => new { path = item.Path, sha256 = item.Checksum }).ToArray(),
            candleCount = candles.Length,
            hashAlgorithm = "SHA-256",
            contentHash
        });
        var source = new ResearchSource(
            sourceId,
            SourceName,
            "MarketDataArchive",
            SourceBaseUri,
            "Spot monthly klines; timestamps in microseconds for 2025 onward",
            "SHA-256",
            sourceContentHash,
            acceptedAtUtc);
        var dataset = new DatasetDefinition(
            datasetId,
            sourceId,
            CreateDatasetName(specification),
            datasetVersion,
            specification.Symbol,
            specification.Timeframe,
            specification.FromUtc,
            specification.ToUtc,
            candles.Length,
            manifest,
            "SHA-256",
            contentHash,
            acceptedAtUtc);

        var validation = new DatasetValidationSummary(
            DuplicateCount: 0,
            GapCount: 0,
            InvalidOhlcCount: 0,
            SequenceIsContiguous: candles.Select((candle, index) => candle.Sequence == index).All(value => value),
            ContentHashReproduced: StringComparer.Ordinal.Equals(contentHash, ComputeCanonicalContentHash(candles)));

        return new AcceptedResearchDataset(source, dataset, candles, validation);
    }

    public static string ComputeCanonicalContentHash(IReadOnlyList<ResearchCandle> candles)
    {
        ArgumentNullException.ThrowIfNull(candles);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var candle in candles)
        {
            var row = string.Create(
                CultureInfo.InvariantCulture,
                $"{candle.Sequence},{ToUnixMicroseconds(candle.OpenTimeUtc)},{ToUnixMicroseconds(candle.CloseTimeUtc)},{CanonicalDecimal(candle.Open)},{CanonicalDecimal(candle.High)},{CanonicalDecimal(candle.Low)},{CanonicalDecimal(candle.Close)},{CanonicalDecimal(candle.Volume ?? throw new InvalidDataException("Volume is required for this dataset."))}\n");
            hash.AppendData(Encoding.UTF8.GetBytes(row));
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private static void EnsureSpecification(DatasetImportSpecification specification, DateTimeOffset acceptedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(specification.Venue) ||
            string.IsNullOrWhiteSpace(specification.MarketType) ||
            string.IsNullOrWhiteSpace(specification.Symbol) ||
            string.IsNullOrWhiteSpace(specification.Timeframe) ||
            string.IsNullOrWhiteSpace(specification.ProviderInterval))
        {
            throw new ArgumentException("Dataset identity fields are required.", nameof(specification));
        }

        if (specification.FromUtc.Offset != TimeSpan.Zero || specification.ToUtc.Offset != TimeSpan.Zero || acceptedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Dataset and acceptance timestamps must use UTC offset.", nameof(specification));
        }

        if (specification.ToUtc <= specification.FromUtc || specification.ExpectedCandleCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(specification));
        }
    }

    private static string VerifyChecksum(BinanceArchiveObject archive)
    {
        var checksumParts = archive.PublishedChecksum.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var expectedFileName = Path.GetFileName(archive.Path);
        if (checksumParts.Length != 2 ||
            checksumParts[0].Length != 64 ||
            checksumParts[0].Any(character => !char.IsAsciiHexDigit(character)) ||
            !StringComparer.Ordinal.Equals(checksumParts[1], expectedFileName))
        {
            throw new InvalidDataException($"Published checksum for '{archive.Path}' is malformed or names another object.");
        }

        var published = checksumParts[0].ToLowerInvariant();
        var actual = Convert.ToHexStringLower(SHA256.HashData(archive.ZipContent));
        if (!StringComparer.Ordinal.Equals(published, actual))
        {
            throw new InvalidDataException($"Archive checksum mismatch for '{archive.Path}': published {published}, actual {actual}.");
        }

        return published;
    }

    private static void ParseArchive(BinanceArchiveObject archiveObject, ICollection<ParsedCandle> destination)
    {
        if (archiveObject.ZipContent.Length > MaxCompressedArchiveBytes)
        {
            throw new InvalidDataException($"Archive '{archiveObject.Path}' exceeds the maximum compressed archive size of {MaxCompressedArchiveBytes} bytes.");
        }

        using var zipStream = new MemoryStream(archiveObject.ZipContent, writable: false);
        using var zip = new ZipArchive(zipStream, ZipArchiveMode.Read);
        var expectedEntryName = Path.GetFileNameWithoutExtension(archiveObject.Path) + ".csv";
        if (zip.Entries.Count != 1 || !StringComparer.Ordinal.Equals(zip.Entries[0].FullName, expectedEntryName))
        {
            throw new InvalidDataException($"Archive '{archiveObject.Path}' must contain only '{expectedEntryName}'.");
        }

        using var entryStream = new BoundedReadStream(zip.Entries[0].Open(), MaxDecompressedArchiveBytes);
        using var reader = new StreamReader(entryStream, new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: false);
        var rowsInArchive = 0;
        var lineNumber = 0;
        string? line;
        while ((line = ReadBoundedLine(reader, archiveObject.Path)) is not null)
        {
            lineNumber++;
            rowsInArchive++;
            if (rowsInArchive > MaxRowsPerArchive || destination.Count >= MaxTotalRows)
            {
                throw new InvalidDataException($"Archive '{archiveObject.Path}' exceeds the maximum row count of {MaxRowsPerArchive} per archive and {MaxTotalRows} total.");
            }

            if (line.Length == 0)
            {
                throw new InvalidDataException($"Archive '{archiveObject.Path}' contains an empty CSV row at line {lineNumber}.");
            }

            destination.Add(ParseCsvRow(archiveObject.Path, lineNumber, line));
        }
    }

    private static string? ReadBoundedLine(StreamReader reader, string archivePath)
    {
        var line = new StringBuilder();
        while (true)
        {
            var character = reader.Read();
            if (character < 0)
            {
                return line.Length == 0 ? null : TrimCarriageReturn(line.ToString());
            }

            if (character == '\n')
            {
                return TrimCarriageReturn(line.ToString());
            }

            if (line.Length >= MaxCsvLineCharacters)
            {
                throw new InvalidDataException($"Archive '{archivePath}' contains a CSV row exceeding the maximum CSV line length of {MaxCsvLineCharacters} characters.");
            }

            line.Append((char)character);
        }
    }

    private static string TrimCarriageReturn(string line) =>
        line.EndsWith('\r') ? line[..^1] : line;

    private static ParsedCandle ParseCsvRow(string archivePath, int lineNumber, string line)
    {
        var fields = line.Split(',');
        if (fields.Length != 12)
        {
            throw new InvalidDataException($"Archive '{archivePath}' line {lineNumber} has {fields.Length} fields; expected 12.");
        }

        try
        {
            var openMicroseconds = long.Parse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture);
            var closeMicroseconds = long.Parse(fields[6], NumberStyles.None, CultureInfo.InvariantCulture);
            var openTime = FromUnixMicroseconds(openMicroseconds);
            if (closeMicroseconds != checked(openMicroseconds + 900_000_000L - 1L))
            {
                throw new InvalidDataException($"Archive '{archivePath}' line {lineNumber} does not represent one exact 15-minute provider interval.");
            }

            return new ParsedCandle(
                openTime,
                ParseDecimal(fields[1]),
                ParseDecimal(fields[2]),
                ParseDecimal(fields[3]),
                ParseDecimal(fields[4]),
                ParseDecimal(fields[5]));
        }
        catch (Exception exception) when (exception is FormatException or OverflowException)
        {
            throw new InvalidDataException($"Archive '{archivePath}' line {lineNumber} contains an invalid integer or decimal value.", exception);
        }
    }

    private static decimal ParseDecimal(string value) =>
        decimal.Parse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    private static void ValidateCompleteSeries(DatasetImportSpecification specification, IReadOnlyList<ParsedCandle> candles)
    {
        var duplicates = candles
            .GroupBy(item => item.OpenTimeUtc)
            .Where(group => group.Count() > 1)
            .Select(group => FormatUtc(group.Key))
            .ToArray();
        if (duplicates.Length != 0)
        {
            throw new InvalidDataException($"Duplicate OpenTimeUtc values: {string.Join(", ", duplicates)}.");
        }

        var gaps = new List<string>();
        for (var index = 1; index < candles.Count; index++)
        {
            var expected = candles[index - 1].OpenTimeUtc.Add(CandleDuration);
            if (candles[index].OpenTimeUtc != expected)
            {
                gaps.Add($"[{FormatUtc(expected)}, {FormatUtc(candles[index].OpenTimeUtc)})");
            }
        }

        if (gaps.Count != 0)
        {
            throw new InvalidDataException($"Missing 15-minute intervals: {string.Join(", ", gaps)}.");
        }

        if (candles.Count != specification.ExpectedCandleCount)
        {
            throw new InvalidDataException($"Candle count is {candles.Count}; expected {specification.ExpectedCandleCount}.");
        }

        if (candles[0].OpenTimeUtc != specification.FromUtc)
        {
            throw new InvalidDataException($"First OpenTimeUtc is {FormatUtc(candles[0].OpenTimeUtc)}; expected {FormatUtc(specification.FromUtc)}.");
        }

        var expectedLast = specification.ToUtc.Subtract(CandleDuration);
        if (candles[^1].OpenTimeUtc != expectedLast)
        {
            throw new InvalidDataException($"Last OpenTimeUtc is {FormatUtc(candles[^1].OpenTimeUtc)}; expected {FormatUtc(expectedLast)}.");
        }

        foreach (var candle in candles)
        {
            _ = new ResearchCandle(
                specification.Symbol,
                specification.Timeframe,
                0,
                candle.OpenTimeUtc,
                candle.OpenTimeUtc.Add(CandleDuration),
                candle.Open,
                candle.High,
                candle.Low,
                candle.Close,
                candle.Volume);
        }
    }

    private static DateTimeOffset FromUnixMicroseconds(long microseconds) =>
        DateTimeOffset.UnixEpoch.AddTicks(checked(microseconds * 10L));

    private static long ToUnixMicroseconds(DateTimeOffset timestamp) =>
        checked((timestamp - DateTimeOffset.UnixEpoch).Ticks / 10L);

    private static string CanonicalDecimal(decimal value) =>
        value.ToString("0.##################", CultureInfo.InvariantCulture);

    private static string Sha256(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static Guid DeterministicGuid(string identity)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(identity));
        Span<byte> guidBytes = stackalloc byte[16];
        bytes.AsSpan(0, 16).CopyTo(guidBytes);
        guidBytes[7] = (byte)((guidBytes[7] & 0x0f) | 0x50);
        guidBytes[8] = (byte)((guidBytes[8] & 0x3f) | 0x80);
        return new Guid(guidBytes);
    }

    private static string CreateDatasetName(DatasetImportSpecification specification) =>
        $"{specification.Venue} {specification.MarketType} {specification.Symbol} {specification.ProviderInterval} {specification.FromUtc:yyyy-MM-dd}/{specification.ToUtc:yyyy-MM-dd}";

    private static string CreateDatasetVersion(DatasetImportSpecification specification) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"binance-spot-{specification.Symbol.ToLowerInvariant()}-{specification.ProviderInterval.ToLowerInvariant()}-{specification.FromUtc:yyyyMMdd}-{specification.ToUtc:yyyyMMdd}-v1");

    private static string FormatUtc(DateTimeOffset value) =>
        value.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private sealed record ArchiveChecksum(string Path, string Checksum);

    private sealed record ParsedCandle(
        DateTimeOffset OpenTimeUtc,
        decimal Open,
        decimal High,
        decimal Low,
        decimal Close,
        decimal Volume);

    private sealed class BoundedReadStream(Stream inner, int maximumBytes) : Stream
    {
        private int _bytesRead;

        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => _bytesRead; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            EnsureNotOversized();
            var allowed = Math.Min(buffer.Length, maximumBytes - _bytesRead);
            var read = inner.Read(buffer[..allowed]);
            _bytesRead += read;
            return read;
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            EnsureNotOversized();
            var allowed = Math.Min(buffer.Length, maximumBytes - _bytesRead);
            var read = await inner.ReadAsync(buffer[..allowed], cancellationToken);
            _bytesRead += read;
            return read;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) inner.Dispose();
            base.Dispose(disposing);
        }

        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        private void EnsureNotOversized()
        {
            if (_bytesRead < maximumBytes)
            {
                return;
            }

            Span<byte> probe = stackalloc byte[1];
            if (inner.Read(probe) != 0)
            {
                throw new InvalidDataException($"Archive entry exceeds the maximum decompressed size of {maximumBytes} bytes.");
            }
        }
    }
}
