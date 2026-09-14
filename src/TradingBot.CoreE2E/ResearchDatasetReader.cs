using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Npgsql;
using TradingBot.Domain;

namespace TradingBot.CoreE2E;

public sealed record ResearchDatasetDefinition(
    Guid DatasetDefinitionId,
    string Version,
    string Symbol,
    string Timeframe,
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    long CandleCount,
    string HashAlgorithm,
    string ContentHash,
    string CanonicalManifestJson);

public sealed record ResearchCandleRow(
    string DatasetVersion,
    string Symbol,
    string Timeframe,
    long Sequence,
    DateTimeOffset OpenTimeUtc,
    DateTimeOffset CloseTimeUtc,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    decimal? Volume);

public sealed record ApprovedResearchDataset(
    ResearchDatasetDefinition Definition,
    IReadOnlyList<Candle> Candles);

public static class CanonicalResearchCandleHash
{
    public static string Compute(IReadOnlyList<ResearchCandleRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var row in rows)
        {
            ArgumentNullException.ThrowIfNull(row);
            if (row.Volume is null)
            {
                throw new InvalidDataException("Canonical Research candle volume must not be null.");
            }

            var line = string.Join(",",
                row.Sequence.ToString(CultureInfo.InvariantCulture),
                UnixMicroseconds(row.OpenTimeUtc).ToString(CultureInfo.InvariantCulture),
                UnixMicroseconds(row.CloseTimeUtc).ToString(CultureInfo.InvariantCulture),
                Decimal(row.Open),
                Decimal(row.High),
                Decimal(row.Low),
                Decimal(row.Close),
                Decimal(row.Volume.Value)) + "\n";
            hash.AppendData(Encoding.UTF8.GetBytes(line));
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private static long UnixMicroseconds(DateTimeOffset value)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new InvalidDataException("Canonical Research candle timestamps must use UTC.");
        }

        var ticks = checked(value.UtcTicks - DateTimeOffset.UnixEpoch.UtcTicks);
        if (ticks % 10 != 0)
        {
            throw new InvalidDataException("Canonical Research timestamps must have microsecond precision.");
        }

        return ticks / 10;
    }

    private static string Decimal(decimal value) => value.ToString("G29", CultureInfo.InvariantCulture);
}

public static class ResearchDatasetValidator
{
    public static void ValidateMetadata(
        ApprovedDatasetIdentity expected,
        ResearchDatasetDefinition actual)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);
        if (actual.DatasetDefinitionId != expected.DatasetDefinitionId ||
            !string.Equals(actual.Version, expected.DatasetVersion, StringComparison.Ordinal) ||
            !string.Equals(actual.Symbol, expected.Symbol, StringComparison.Ordinal) ||
            !string.Equals(actual.Timeframe, expected.Timeframe.ToString(), StringComparison.Ordinal) ||
            actual.FromUtc != expected.FromUtc ||
            actual.ToUtc != expected.ToUtc ||
            actual.CandleCount != expected.CandleCount ||
            !string.Equals(actual.HashAlgorithm, expected.HashAlgorithm, StringComparison.Ordinal) ||
            !string.Equals(actual.ContentHash, expected.ContentHash, StringComparison.Ordinal))
        {
            throw new InvalidDataException("Persisted Research dataset metadata does not match the approved Core E2E manifest.");
        }

        ValidateCanonicalManifest(expected, actual.CanonicalManifestJson);
    }

    public static ApprovedResearchDataset Translate(
        ApprovedDatasetIdentity expected,
        Instrument instrument,
        DataProviderId provider,
        IReadOnlyList<ResearchCandleRow> rows,
        ResearchDatasetDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(instrument);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(definition);
        ValidateMetadata(expected, definition);
        if (!string.Equals(instrument.Symbol, expected.Symbol, StringComparison.Ordinal))
        {
            throw new InvalidDataException("Core instrument symbol does not match the approved Research dataset.");
        }
        if (rows.Count != expected.CandleCount)
        {
            throw new InvalidDataException("Research candle count does not match the approved dataset.");
        }

        var candles = new Candle[rows.Count];
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index] ?? throw new InvalidDataException("Research candles cannot contain null rows.");
            var expectedOpen = expected.FromUtc.AddTicks(checked(index * expected.Timeframe.Duration.Ticks));
            if (row.Sequence != index ||
                !string.Equals(row.DatasetVersion, expected.DatasetVersion, StringComparison.Ordinal) ||
                !string.Equals(row.Symbol, expected.Symbol, StringComparison.Ordinal) ||
                !string.Equals(row.Timeframe, expected.Timeframe.ToString(), StringComparison.Ordinal) ||
                row.OpenTimeUtc != expectedOpen ||
                row.CloseTimeUtc != expectedOpen.Add(expected.Timeframe.Duration) ||
                row.Volume is null)
            {
                throw new InvalidDataException("Research candle identity, sequence, coverage, or interval is not canonical.");
            }

            try
            {
                candles[index] = new Candle(
                    instrument,
                    expected.Timeframe,
                    row.OpenTimeUtc,
                    row.CloseTimeUtc,
                    row.Open,
                    row.High,
                    row.Low,
                    row.Close,
                    row.Volume.Value,
                    provider,
                    expected.DatasetVersion);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException("Research candle cannot be translated to the approved Core domain identity.", exception);
            }
        }

        if (candles.Length > 0 && candles[^1].CloseTimeUtc != expected.ToUtc)
        {
            throw new InvalidDataException("Research candle coverage does not end at the approved exclusive boundary.");
        }

        var reproducedHash = CanonicalResearchCandleHash.Compute(rows);
        if (!string.Equals(reproducedHash, expected.ContentHash, StringComparison.Ordinal))
        {
            throw new InvalidDataException("Retrieved Research candle content does not match the approved SHA-256.");
        }

        return new ApprovedResearchDataset(definition, Array.AsReadOnly(candles));
    }

    private static void ValidateCanonicalManifest(
        ApprovedDatasetIdentity expected,
        string canonicalManifestJson)
    {
        try
        {
            using var document = JsonDocument.Parse(canonicalManifestJson);
            var root = document.RootElement;
            var valid =
                Text(root, "fromUtc") == expected.FromUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture) &&
                Text(root, "toUtc") == expected.ToUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture) &&
                Text(root, "symbol") == expected.Symbol &&
                Text(root, "timeframe") == expected.Timeframe.ToString() &&
                root.GetProperty("candleCount").GetInt64() == expected.CandleCount &&
                Text(root, "contentHash") == expected.ContentHash &&
                Text(root, "hashAlgorithm") == expected.HashAlgorithm &&
                Text(root, "contentRow") == "Sequence,OpenTimeUnixMicroseconds,CloseTimeUnixMicroseconds,Open,High,Low,Close,Volume" &&
                Text(root, "decimalRule") == "invariant base-10 normalized without insignificant trailing zeros; no floating-point conversion" &&
                Text(root, "sequenceRule") == "zero-based contiguous after complete validation" &&
                Text(root, "timestampUnit") == "microseconds" &&
                Text(root, "candleOrdering") == "OpenTimeUtc ascending" &&
                Text(root, "contentEncoding") == "UTF-8 without BOM; LF line endings" &&
                Text(root, "canonicalizationVersion") == "R5.CANDLE_CANONICAL.V1" &&
                Text(root, "canonicalCloseTimeSemantics") == "exclusive interval end";
            if (!valid)
            {
                throw new InvalidDataException("Research canonical manifest does not match the approved dataset/hash contract.");
            }
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidDataException("Research canonical manifest is missing or malformed.", exception);
        }
    }

    private static string Text(JsonElement root, string propertyName) =>
        root.GetProperty(propertyName).GetString() ??
        throw new InvalidDataException($"Research canonical manifest property '{propertyName}' is null.");
}

public interface IResearchDatasetReader
{
    Task<ApprovedResearchDataset> ReadAsync(
        string connectionString,
        CoreE2EManifest manifest,
        CancellationToken cancellationToken = default);
}

public sealed class ResearchDatasetReader : IResearchDatasetReader
{
    private const string MetadataSql = """
        SELECT "DatasetDefinitionId", "Version", "Symbol", "Timeframe", "FromUtc", "ToUtc",
               "CandleCount", "HashAlgorithm", "ContentHash", "CanonicalManifestJson"::text
        FROM research.dataset_definitions
        WHERE "DatasetDefinitionId" = @datasetDefinitionId;
        """;

    private const string CandlesSql = """
        SELECT "DatasetVersion", "Symbol", "Timeframe", "Sequence", "OpenTimeUtc", "CloseTimeUtc",
               "Open", "High", "Low", "Close", "Volume"
        FROM research.candles
        WHERE "DatasetVersion" = @datasetVersion
        ORDER BY "Sequence";
        """;

    public async Task<ApprovedResearchDataset> ReadAsync(
        string connectionString,
        CoreE2EManifest manifest,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(manifest);

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.RepeatableRead,
            cancellationToken);
        await using (var readOnly = new NpgsqlCommand("SET TRANSACTION READ ONLY;", connection, transaction))
        {
            await readOnly.ExecuteNonQueryAsync(cancellationToken);
        }

        var definition = await ReadDefinitionAsync(connection, transaction, manifest.Dataset, cancellationToken);
        ResearchDatasetValidator.ValidateMetadata(manifest.Dataset, definition);
        var rows = await ReadCandlesAsync(connection, transaction, manifest.Dataset, cancellationToken);
        var result = ResearchDatasetValidator.Translate(
            manifest.Dataset,
            manifest.Instrument,
            manifest.Provider,
            rows,
            definition);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    private static async Task<ResearchDatasetDefinition> ReadDefinitionAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        ApprovedDatasetIdentity expected,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(MetadataSql, connection, transaction);
        command.Parameters.AddWithValue("datasetDefinitionId", expected.DatasetDefinitionId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidDataException("Approved Research dataset definition was not found.");
        }

        var result = new ResearchDatasetDefinition(
            reader.GetGuid(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            Utc(reader.GetFieldValue<DateTime>(4)),
            Utc(reader.GetFieldValue<DateTime>(5)),
            reader.GetInt64(6),
            reader.GetString(7),
            reader.GetString(8),
            reader.GetString(9));
        if (await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidDataException("Approved DatasetDefinitionId resolved to multiple rows.");
        }

        return result;
    }

    private static async Task<IReadOnlyList<ResearchCandleRow>> ReadCandlesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        ApprovedDatasetIdentity expected,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(CandlesSql, connection, transaction);
        command.Parameters.AddWithValue("datasetVersion", expected.DatasetVersion);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<ResearchCandleRow>(checked((int)expected.CandleCount));
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(new ResearchCandleRow(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetInt64(3),
                Utc(reader.GetFieldValue<DateTime>(4)),
                Utc(reader.GetFieldValue<DateTime>(5)),
                reader.GetDecimal(6),
                reader.GetDecimal(7),
                reader.GetDecimal(8),
                reader.GetDecimal(9),
                reader.IsDBNull(10) ? null : reader.GetDecimal(10)));
        }

        return Array.AsReadOnly(rows.ToArray());
    }

    private static DateTimeOffset Utc(DateTime value) => new(
        DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
