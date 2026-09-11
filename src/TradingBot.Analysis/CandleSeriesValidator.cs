using TradingBot.Domain;

namespace TradingBot.Analysis;

internal static class CandleSeriesValidator
{
    public static void Validate(IReadOnlyList<Candle> candles, string parameterName)
    {
        if (candles.Count == 0)
        {
            return;
        }

        var first = candles[0] ??
            throw new ArgumentException("A candle series cannot contain null values.", parameterName);

        for (var index = 1; index < candles.Count; index++)
        {
            var previous = candles[index - 1];
            var current = candles[index] ??
                throw new ArgumentException("A candle series cannot contain null values.", parameterName);

            if (current.Instrument != first.Instrument ||
                current.Timeframe != first.Timeframe ||
                current.Provider != first.Provider)
            {
                throw new ArgumentException(
                    "Analysis requires one instrument, timeframe, and provider stream.",
                    parameterName);
            }

            if (current.OpenTimeUtc != previous.CloseTimeUtc)
            {
                throw new ArgumentException(
                    "Analysis requires strictly ordered, contiguous candles.",
                    parameterName);
            }
        }
    }
}
