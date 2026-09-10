using TradingBot.Domain;

namespace TradingBot.MarketData;

public interface IMarketDataProvider
{
    IAsyncEnumerable<Candle> GetCandlesAsync(
        MarketDataRequest request,
        CancellationToken cancellationToken = default);
}
