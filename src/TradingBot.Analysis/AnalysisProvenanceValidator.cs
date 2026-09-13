using TradingBot.Domain;

namespace TradingBot.Analysis;

internal static class AnalysisProvenanceValidator
{
    public static void ValidateFreshness(
        IReadOnlyList<Candle> candles,
        ZoneFreshnessResult freshness,
        SupplyDemandOptions options,
        string freshnessParameterName)
    {
        ArgumentNullException.ThrowIfNull(candles);
        ArgumentNullException.ThrowIfNull(freshness);
        ArgumentNullException.ThrowIfNull(options);

        if (!SupplyDemandOptionsEqual(freshness.SupplyDemand.Options, options))
        {
            throw new ArgumentException(
                "The supplied P4 result must use the complete effective P3/P1 options.",
                freshnessParameterName);
        }

        var source = freshness.SupplyDemand.SourceCandles;
        if (source.Count != candles.Count)
        {
            throw new ArgumentException(
                "The supplied P4 result must originate from the complete canonical candle stream.",
                freshnessParameterName);
        }

        for (var index = 0; index < candles.Count; index++)
        {
            if (candles[index] != source[index])
            {
                throw new ArgumentException(
                    "The supplied P4 result must originate from the complete canonical candle stream.",
                    freshnessParameterName);
            }
        }

        var zones = freshness.SupplyDemand.Zones.ToHashSet(ReferenceEqualityComparer.Instance);
        if (freshness.Events.Any(value => !zones.Contains(value.Zone)) ||
            freshness.Zones.Any(value => !zones.Contains(value.Zone)))
        {
            throw new ArgumentException(
                "P4 events and summaries must reference the exact originating P3 zones.",
                freshnessParameterName);
        }
    }

    public static bool SupplyDemandOptionsEqual(
        SupplyDemandOptions left,
        SupplyDemandOptions right) =>
        left.MaximumBaseCandles == right.MaximumBaseCandles &&
        left.BaseMaxRangeAtr == right.BaseMaxRangeAtr &&
        left.BaseMaxBodyRange == right.BaseMaxBodyRange &&
        left.LegMinBodyAtr == right.LegMinBodyAtr &&
        left.FeatureOptions.AtrPeriod == right.FeatureOptions.AtrPeriod &&
        left.FeatureOptions.AtrPercentileLookback == right.FeatureOptions.AtrPercentileLookback;
}
