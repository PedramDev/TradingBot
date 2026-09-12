using Research.Domain.MarketData;

namespace Research.Application.Backtesting;

internal static class CandleStreamValidator
{
    public static void Validate(IReadOnlyList<ResearchCandle> candles, string parameterName)
    {
        for (var index = 1; index < candles.Count; index++)
        {
            var previous = candles[index - 1];
            var current = candles[index];
            if (current.Sequence <= previous.Sequence ||
                current.OpenTimeUtc <= previous.OpenTimeUtc ||
                current.CloseTimeUtc <= previous.CloseTimeUtc ||
                !StringComparer.Ordinal.Equals(current.Symbol, previous.Symbol) ||
                !StringComparer.Ordinal.Equals(current.Timeframe, previous.Timeframe) ||
                !StringComparer.Ordinal.Equals(current.DatasetVersion, previous.DatasetVersion))
            {
                throw new ArgumentException(
                    "Candles must have one identity and strictly increasing sequence, open time, and close time.",
                    parameterName);
            }
        }
    }
}
