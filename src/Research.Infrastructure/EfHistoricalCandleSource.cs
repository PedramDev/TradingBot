using Microsoft.EntityFrameworkCore;
using Research.Contracts;
using Research.Domain.MarketData;
using Research.Infrastructure.Persistence;

namespace Research.Infrastructure.Repositories;

public sealed class EfHistoricalCandleSource(ResearchDbContext dbContext) : IHistoricalCandleSource
{
    public async Task<IReadOnlyList<ResearchCandle>> LoadAsync(
        CandleRangeRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return await dbContext.Candles
            .AsNoTracking()
            .Where(candle =>
                candle.DatasetVersion == request.DatasetVersion &&
                candle.Symbol == request.Symbol &&
                candle.Timeframe == request.Timeframe &&
                candle.CloseTimeUtc >= request.FromUtc &&
                candle.CloseTimeUtc <= request.ToUtc)
            .OrderBy(candle => candle.Sequence)
            .Select(candle => new ResearchCandle(
                candle.Symbol,
                candle.Timeframe,
                candle.Sequence,
                candle.OpenTimeUtc,
                candle.CloseTimeUtc,
                candle.Open,
                candle.High,
                candle.Low,
                candle.Close,
                candle.Volume,
                candle.DatasetVersion))
            .ToListAsync(cancellationToken);
    }
}
