using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Research.Application.MarketData;
using Research.Infrastructure.Persistence;
using Research.Infrastructure.Repositories;

namespace Research.Infrastructure.IntegrationTests;

public sealed class EfAcceptedDatasetStoreTests
{
    [PostgresFact]
    public async Task AcceptedDatasetRows_WhenMutated_AreRejectedByPostgreSql()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        await using var context = new ResearchDbContext(options);
        await context.Database.MigrateAsync();
        var dataset = CreateAcceptedDataset();
        await new EfAcceptedDatasetStore(context).SaveAsync(
            dataset.Source, dataset.DatasetDefinition, dataset.Candles, CancellationToken.None);

        var candleUpdate = await Assert.ThrowsAsync<PostgresException>(() =>
            context.Database.ExecuteSqlRawAsync("UPDATE research.candles SET \"Volume\" = \"Volume\" + 1"));
        Assert.Equal("55000", candleUpdate.SqlState);

        var definitionDelete = await Assert.ThrowsAsync<PostgresException>(() =>
            context.Database.ExecuteSqlRawAsync("DELETE FROM research.dataset_definitions"));
        Assert.Equal("55000", definitionDelete.SqlState);

        var sourceUpdate = await Assert.ThrowsAsync<PostgresException>(() =>
            context.Database.ExecuteSqlRawAsync("UPDATE research.research_sources SET \"Revision\" = \"Revision\" || ' changed'"));
        Assert.Equal("55000", sourceUpdate.SqlState);

        var lastCandle = dataset.Candles[^1];
        var additionalCandle = new Research.Domain.MarketData.ResearchCandle(
            lastCandle.Symbol,
            lastCandle.Timeframe,
            dataset.Candles.Count,
            lastCandle.OpenTimeUtc.AddMinutes(15),
            lastCandle.CloseTimeUtc.AddMinutes(15),
            lastCandle.Open,
            lastCandle.High,
            lastCandle.Low,
            lastCandle.Close,
            lastCandle.Volume,
            lastCandle.DatasetVersion);
        var candleInsert = await Assert.ThrowsAsync<PostgresException>(() =>
            context.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO research.candles
                    ("Id", "DatasetVersion", "Symbol", "Timeframe", "Sequence", "OpenTimeUtc", "CloseTimeUtc", "Open", "High", "Low", "Close", "Volume")
                VALUES
                    ({Guid.NewGuid()}, {additionalCandle.DatasetVersion}, {additionalCandle.Symbol}, {additionalCandle.Timeframe},
                     {additionalCandle.Sequence}, {additionalCandle.OpenTimeUtc}, {additionalCandle.CloseTimeUtc},
                     {additionalCandle.Open}, {additionalCandle.High}, {additionalCandle.Low}, {additionalCandle.Close}, {additionalCandle.Volume})
                """));
        Assert.Equal("55000", candleInsert.SqlState);
    }

    [PostgresFact]
    public async Task UnacceptedCandleMutationsRemainAllowed_WhileAcceptedMutationsAreRejected()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        await using var context = new ResearchDbContext(options);
        await context.Database.MigrateAsync();
        var dataset = CreateAcceptedDataset();
        await new EfAcceptedDatasetStore(context).SaveAsync(
            dataset.Source, dataset.DatasetDefinition, dataset.Candles, CancellationToken.None);

        var unacceptedId = Guid.NewGuid();
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO research.candles
                ("Id", "DatasetVersion", "Symbol", "Timeframe", "Sequence", "OpenTimeUtc", "CloseTimeUtc", "Open", "High", "Low", "Close", "Volume")
            VALUES
                ({unacceptedId}, {"unaccepted-version"}, {"XAUTUSDT"}, {"M15"}, {0},
                 {new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero)},
                 {new DateTimeOffset(2026, 7, 1, 0, 15, 0, TimeSpan.Zero)}, {1m}, {2m}, {0.5m}, {1.5m}, {1m})
            """);
        await context.Database.ExecuteSqlInterpolatedAsync($"UPDATE research.candles SET \"Volume\" = \"Volume\" + 1 WHERE \"Id\" = {unacceptedId}");
        await context.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM research.candles WHERE \"Id\" = {unacceptedId}");

        var acceptedUpdate = await Assert.ThrowsAsync<PostgresException>(() =>
            context.Database.ExecuteSqlInterpolatedAsync($"UPDATE research.candles SET \"Volume\" = \"Volume\" + 1 WHERE \"DatasetVersion\" = {dataset.DatasetDefinition.Version}"));
        Assert.Equal("55000", acceptedUpdate.SqlState);
    }

    [PostgresFact]
    public async Task SaveAsync_WhenAcceptedDatasetIsRetried_PersistsOneCoherentDataset()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        await using (var migrationContext = new ResearchDbContext(options))
        {
            await migrationContext.Database.MigrateAsync();
        }

        var dataset = CreateAcceptedDataset();
        var rebuiltDataset = CreateAcceptedDataset(dataset.Source.RetrievedAtUtc.AddHours(1));
        await using (var firstContext = new ResearchDbContext(options))
        {
            var first = await new EfAcceptedDatasetStore(firstContext).SaveAsync(
                dataset.Source, dataset.DatasetDefinition, dataset.Candles, CancellationToken.None);
            Assert.False(first.AlreadyExisted);
        }

        await using (var retryContext = new ResearchDbContext(options))
        {
            var retry = await new EfAcceptedDatasetStore(retryContext).SaveAsync(
                rebuiltDataset.Source, rebuiltDataset.DatasetDefinition, rebuiltDataset.Candles, CancellationToken.None);
            Assert.True(retry.AlreadyExisted);
        }

        await using var verification = new ResearchDbContext(options);
        Assert.Equal(1, await verification.ResearchSources.CountAsync());
        Assert.Equal(1, await verification.DatasetDefinitions.CountAsync());
        Assert.Equal(2, await verification.Candles.CountAsync());
        Assert.Equal(dataset.DatasetDefinition.ContentHash,
            BinanceArchiveDatasetBuilder.ComputeCanonicalContentHash(
                await new EfHistoricalCandleSource(verification).LoadAsync(
                    new Research.Contracts.CandleRangeRequest(
                        dataset.DatasetDefinition.Symbol,
                        dataset.DatasetDefinition.Timeframe,
                        dataset.Candles[0].CloseTimeUtc,
                        dataset.Candles[^1].CloseTimeUtc,
                        dataset.DatasetDefinition.Version),
                    CancellationToken.None)));
    }

    private static AcceptedResearchDataset CreateAcceptedDataset(DateTimeOffset? acceptedAtUtc = null)
    {
        const string path = "data/spot/monthly/klines/XAUTUSDT/15m/XAUTUSDT-15m-2026-06.zip";
        const string csv =
            "1780272000000000,4523.33000000,4527.67000000,4521.01000000,4522.52000000,15.20060000,1780272899999999,68773.68448900,311,9.22380000,41726.52676600,0\n" +
            "1780272900000000,4522.53000000,4526.10000000,4521.33000000,4525.98000000,8.22420000,1780273799999999,37196.52168200,209,6.29320000,28461.40437300,0\n";
        var zip = CreateZip("XAUTUSDT-15m-2026-06.csv", csv);
        var checksum = Convert.ToHexStringLower(SHA256.HashData(zip));
        var from = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
        return BinanceArchiveDatasetBuilder.Build(
            new DatasetImportSpecification("Binance", "Spot", "XAUTUSDT", "M15", "15m", from, from.AddMinutes(30), 2, [path]),
            [new BinanceArchiveObject(path, $"{checksum}  XAUTUSDT-15m-2026-06.zip", zip)],
            acceptedAtUtc ?? new DateTimeOffset(2026, 9, 14, 12, 0, 0, TimeSpan.Zero));
    }

    private static byte[] CreateZip(string entryName, string content)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry(entryName, CompressionLevel.NoCompression);
            entry.LastWriteTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
            using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
            writer.Write(content);
        }

        return output.ToArray();
    }
}
