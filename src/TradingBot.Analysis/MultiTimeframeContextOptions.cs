using TradingBot.Domain;

namespace TradingBot.Analysis;

public sealed record MultiTimeframeContextOptions
{
    public MultiTimeframeContextOptions(IReadOnlyList<Timeframe> timeframes)
    {
        ArgumentNullException.ThrowIfNull(timeframes);
        if (timeframes.Count == 0)
        {
            throw new ArgumentException("At least one timeframe is required.", nameof(timeframes));
        }

        for (var index = 1; index < timeframes.Count; index++)
        {
            if (timeframes[index].Minutes <= timeframes[index - 1].Minutes)
            {
                throw new ArgumentException(
                    "Configured timeframes must be unique and strictly increasing by duration.",
                    nameof(timeframes));
            }
        }

        Timeframes = Array.AsReadOnly(timeframes.ToArray());
    }

    public IReadOnlyList<Timeframe> Timeframes { get; }
}
