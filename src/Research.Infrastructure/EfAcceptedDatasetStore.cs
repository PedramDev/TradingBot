using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Research.Domain.Foundation;
using Research.Domain.MarketData;
using Research.Infrastructure.Persistence;
using Research.Infrastructure.Persistence.Entities;

namespace Research.Infrastructure.Repositories;

public sealed record DatasetSaveResult(bool AlreadyExisted);

public sealed class EfAcceptedDatasetStore(ResearchDbContext dbContext)
{
    public async Task<DatasetSaveResult> SaveAsync(
        ResearchSource source,
        DatasetDefinition dataset,
        IReadOnlyList<ResearchCandle> candles,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentNullException.ThrowIfNull(candles);
        cancellationToken.ThrowIfCancellationRequested();
        ValidateInput(source, dataset, candles);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var identities = new[]
        {
            $"accepted-dataset-source:{source.SourceId:N}",
            $"accepted-dataset-id:{dataset.DatasetDefinitionId:N}",
            $"accepted-dataset-natural:{dataset.Name.Length}:{dataset.Name}{dataset.Version.Length}:{dataset.Version}",
            $"accepted-dataset-version:{dataset.Version}"
        };
        foreach (var identity in identities.Order(StringComparer.Ordinal))
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({identity}, 0))",
                cancellationToken);
        }

        var existingSources = await dbContext.ResearchSources.AsNoTracking()
            .Where(item => item.SourceId == source.SourceId ||
                           (item.Reference == source.Reference && item.Revision == source.Revision && item.ContentHash == source.ContentHash))
            .Take(2)
            .ToListAsync(cancellationToken);
        var existingDatasets = await dbContext.DatasetDefinitions.AsNoTracking()
            .Where(item => item.DatasetDefinitionId == dataset.DatasetDefinitionId ||
                           (item.Name == dataset.Name && item.Version == dataset.Version))
            .Take(2)
            .ToListAsync(cancellationToken);
        var existingCandles = await dbContext.Candles.AsNoTracking()
            .Where(item => item.DatasetVersion == dataset.Version)
            .OrderBy(item => item.Sequence)
            .ToListAsync(cancellationToken);

        if (existingSources.Count != 0 || existingDatasets.Count != 0 || existingCandles.Count != 0)
        {
            if (existingSources.Count == 1 && existingDatasets.Count == 1 &&
                SourceMatches(existingSources[0], source) &&
                DatasetMatches(existingDatasets[0], dataset) &&
                CandlesMatch(existingCandles, candles))
            {
                await transaction.CommitAsync(cancellationToken);
                return new DatasetSaveResult(AlreadyExisted: true);
            }

            throw new InvalidOperationException("Accepted dataset identity already exists with different or incomplete content.");
        }

        dbContext.ResearchSources.Add(Map(source));
        await dbContext.SaveChangesAsync(cancellationToken);

        dbContext.Candles.AddRange(candles.Select(item => Map(item, dataset.Version)));
        await dbContext.SaveChangesAsync(cancellationToken);

        dbContext.DatasetDefinitions.Add(Map(dataset));
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new DatasetSaveResult(AlreadyExisted: false);
    }

    private static void ValidateInput(
        ResearchSource source,
        DatasetDefinition dataset,
        IReadOnlyList<ResearchCandle> candles)
    {
        if (dataset.SourceId != source.SourceId || dataset.CandleCount != candles.Count)
        {
            throw new ArgumentException("Source, dataset definition, and candles must form one coherent dataset.", nameof(dataset));
        }

        for (var index = 0; index < candles.Count; index++)
        {
            var candle = candles[index];
            if (candle.Sequence != index ||
                !StringComparer.Ordinal.Equals(candle.DatasetVersion, dataset.Version) ||
                !StringComparer.Ordinal.Equals(candle.Symbol, dataset.Symbol) ||
                !StringComparer.Ordinal.Equals(candle.Timeframe, dataset.Timeframe))
            {
                throw new ArgumentException("Candle identity and sequence must match the dataset definition.", nameof(candles));
            }
        }
    }

    private static bool SourceMatches(ResearchSourceEntity entity, ResearchSource source) =>
        entity.SourceId == source.SourceId &&
        entity.Name == source.Name &&
        entity.SourceType == source.SourceType &&
        entity.Reference == source.Reference &&
        entity.Revision == source.Revision &&
        entity.HashAlgorithm == source.HashAlgorithm &&
        entity.ContentHash == source.ContentHash;

    private static bool DatasetMatches(DatasetDefinitionEntity entity, DatasetDefinition dataset) =>
        entity.DatasetDefinitionId == dataset.DatasetDefinitionId &&
        entity.SourceId == dataset.SourceId &&
        entity.Name == dataset.Name &&
        entity.Version == dataset.Version &&
        entity.Symbol == dataset.Symbol &&
        entity.Timeframe == dataset.Timeframe &&
        entity.FromUtc == dataset.FromUtc &&
        entity.ToUtc == dataset.ToUtc &&
        entity.CandleCount == dataset.CandleCount &&
        JsonNode.DeepEquals(JsonNode.Parse(entity.CanonicalManifestJson), JsonNode.Parse(dataset.CanonicalManifestJson)) &&
        entity.HashAlgorithm == dataset.HashAlgorithm &&
        entity.ContentHash == dataset.ContentHash;

    private static bool CandlesMatch(IReadOnlyList<ResearchCandleEntity> entities, IReadOnlyList<ResearchCandle> candles)
    {
        if (entities.Count != candles.Count)
        {
            return false;
        }

        for (var index = 0; index < candles.Count; index++)
        {
            var entity = entities[index];
            var candle = candles[index];
            if (entity.Id != CandleId(entity.DatasetVersion, entity.Symbol, entity.Timeframe, entity.OpenTimeUtc) ||
                entity.DatasetVersion != candle.DatasetVersion ||
                entity.Symbol != candle.Symbol ||
                entity.Timeframe != candle.Timeframe ||
                entity.Sequence != candle.Sequence ||
                entity.OpenTimeUtc != candle.OpenTimeUtc ||
                entity.CloseTimeUtc != candle.CloseTimeUtc ||
                entity.Open != candle.Open || entity.High != candle.High || entity.Low != candle.Low ||
                entity.Close != candle.Close || entity.Volume != candle.Volume)
            {
                return false;
            }
        }

        return true;
    }

    private static ResearchSourceEntity Map(ResearchSource source) => new()
    {
        SourceId = source.SourceId,
        Name = source.Name,
        SourceType = source.SourceType,
        Reference = source.Reference,
        Revision = source.Revision,
        HashAlgorithm = source.HashAlgorithm,
        ContentHash = source.ContentHash,
        RetrievedAtUtc = source.RetrievedAtUtc
    };

    private static DatasetDefinitionEntity Map(DatasetDefinition dataset) => new()
    {
        DatasetDefinitionId = dataset.DatasetDefinitionId,
        SourceId = dataset.SourceId,
        Name = dataset.Name,
        Version = dataset.Version,
        Symbol = dataset.Symbol,
        Timeframe = dataset.Timeframe,
        FromUtc = dataset.FromUtc,
        ToUtc = dataset.ToUtc,
        CandleCount = dataset.CandleCount,
        CanonicalManifestJson = dataset.CanonicalManifestJson,
        HashAlgorithm = dataset.HashAlgorithm,
        ContentHash = dataset.ContentHash,
        CreatedAtUtc = dataset.CreatedAtUtc
    };

    private static ResearchCandleEntity Map(ResearchCandle candle, string datasetVersion) => new()
    {
        Id = CandleId(datasetVersion, candle.Symbol, candle.Timeframe, candle.OpenTimeUtc),
        DatasetVersion = datasetVersion,
        Symbol = candle.Symbol,
        Timeframe = candle.Timeframe,
        Sequence = candle.Sequence,
        OpenTimeUtc = candle.OpenTimeUtc,
        CloseTimeUtc = candle.CloseTimeUtc,
        Open = candle.Open,
        High = candle.High,
        Low = candle.Low,
        Close = candle.Close,
        Volume = candle.Volume
    };

    private static Guid CandleId(string datasetVersion, string symbol, string timeframe, DateTimeOffset openTimeUtc)
    {
        var identity = $"research-candle|{datasetVersion}|{symbol}|{timeframe}|{openTimeUtc:O}";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(identity));
        Span<byte> guidBytes = stackalloc byte[16];
        bytes.AsSpan(0, 16).CopyTo(guidBytes);
        guidBytes[7] = (byte)((guidBytes[7] & 0x0f) | 0x50);
        guidBytes[8] = (byte)((guidBytes[8] & 0x3f) | 0x80);
        return new Guid(guidBytes);
    }
}
