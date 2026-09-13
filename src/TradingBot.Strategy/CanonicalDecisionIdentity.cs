using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using TradingBot.Analysis;

namespace TradingBot.Strategy;

internal static class CanonicalDecisionIdentity
{
    private const string ConfigurationSchema = "P13.CONFIGURATION.BINARY.V1";
    private const string DecisionIdSchema = "P13.DECISION_ID.BINARY.V1";

    public static string ConfigurationFingerprint(DecisionScoringOptions options)
    {
        using var stream = new MemoryStream();
        WriteString(stream, ConfigurationSchema);
        WriteString(stream, StrategyDecisionResult.CurrentDefinitionVersion);
        WriteInt32(stream, options.EntryTimeframe.Minutes);
        WriteInt32(stream, (int)options.ZoneMetric);
        WriteMapping(stream, options.ZoneMapping);
        WriteInt32(stream, (int)options.ReactionMetric);
        WriteMapping(stream, options.ReactionMapping);
        WriteInt32(stream, (int)options.ApproachMetric);
        WriteMapping(stream, options.ApproachMapping);
        WriteDecimal(stream, options.ZoneWeight);
        WriteDecimal(stream, options.ReactionWeight);
        WriteDecimal(stream, options.ApproachWeight);
        WriteDecimal(stream, options.MinimumAcceptanceScore);
        return Hash(stream);
    }

    public static DecisionId DecisionId(
        SetupId setupId,
        DateTimeOffset decisionTimestamp,
        string configurationFingerprint,
        DecisionAuditEvidence evidence)
    {
        using var stream = new MemoryStream();
        WriteString(stream, DecisionIdSchema);
        WriteString(stream, setupId.Value);
        WriteInt64(stream, decisionTimestamp.UtcTicks);
        WriteString(stream, StrategyDecisionResult.CurrentDefinitionVersion);
        WriteString(stream, configurationFingerprint);
        WriteString(stream, CandleFeatureSeries.CurrentDefinitionVersion);
        WriteString(stream, SupplyDemandResult.CurrentDefinitionVersion);
        WriteString(stream, ZoneFreshnessResult.CurrentDefinitionVersion);
        WriteString(stream, ZoneReactionResult.CurrentDefinitionVersion);
        WriteString(stream, ApproachQualityResult.CurrentDefinitionVersion);
        WriteString(stream, MultiTimeframeContextResult.CurrentDefinitionVersion);
        WriteString(stream, SetupDetectionResult.CurrentDefinitionVersion);
        WriteSetupDetectionOptions(stream, evidence.Trigger.Evidence.SetupDetectionOptions);
        WriteSupplyDemandOptions(stream, evidence.SupplyDemandOptions);
        WriteZoneReactionOptions(stream, evidence.ReactionOptions);
        WriteApproachOptions(stream, evidence.ApproachOptions);
        WriteContext(stream, evidence.Context);
        WriteMetric(stream, evidence.ZoneMetric);
        WriteMetric(stream, evidence.ReactionMetric);
        WriteMetric(stream, evidence.ApproachMetric);
        return new DecisionId(Hash(stream));
    }

    private static void WriteSetupDetectionOptions(Stream stream, SetupDetectionOptions options)
    {
        WriteInt32(stream, options.Timeframe.Minutes);
        WriteInt32(stream, options.MaxWatchingBars);
    }

    private static void WriteSupplyDemandOptions(Stream stream, SupplyDemandOptions options)
    {
        WriteInt32(stream, options.FeatureOptions.AtrPeriod);
        WriteInt32(stream, options.FeatureOptions.AtrPercentileLookback);
        WriteInt32(stream, options.MaximumBaseCandles);
        WriteDecimal(stream, options.BaseMaxRangeAtr);
        WriteDecimal(stream, options.BaseMaxBodyRange);
        WriteDecimal(stream, options.LegMinBodyAtr);
    }

    private static void WriteZoneReactionOptions(Stream stream, ZoneReactionOptions options)
    {
        WriteSupplyDemandOptions(stream, options.SupplyDemandOptions);
        WriteDecimal(stream, options.MinimumRejectionWickRange);
        WriteDecimal(stream, options.MinimumRejectionCloseLocation);
        WriteDecimal(stream, options.MinimumRejectionPenetrationFraction);
        WriteInt32(stream, options.AcceptanceConsecutiveCloses);
    }

    private static void WriteApproachOptions(Stream stream, ApproachQualityOptions options)
    {
        WriteSupplyDemandOptions(stream, options.SupplyDemandOptions);
        WriteInt32(stream, options.LookbackBars);
    }

    private static void WriteContext(Stream stream, MultiTimeframeContextResult context)
    {
        WriteInt32(stream, context.Options.Timeframes.Count);
        foreach (var timeframe in context.Options.Timeframes)
        {
            WriteInt32(stream, timeframe.Minutes);
        }

        var identity = context.SourceIdentity!;
        WriteString(stream, identity.Instrument.Venue);
        WriteString(stream, identity.Instrument.Symbol);
        WriteString(stream, identity.Instrument.BaseAsset);
        WriteString(stream, identity.Instrument.QuoteAsset);
        WriteString(stream, identity.Instrument.InstrumentType);
        WriteString(stream, identity.Provider.Value);
        WriteNullableString(stream, identity.SourceVersion);
        WriteInt32(stream, (int)context.Relationship);
        WriteInt32(stream, context.Slices.Count);
        foreach (var slice in context.Slices.OrderBy(value => value.Timeframe.Minutes))
        {
            WriteInt32(stream, slice.Timeframe.Minutes);
            WriteNullableMarketRegimeOptions(stream, slice.MarketRegimeOptions);
            WriteNullableSwingOptions(stream, slice.SwingStructureOptions);
            WriteNullableLiquidityOptions(stream, slice.LiquiditySweepOptions);
        }
    }

    private static void WriteNullableMarketRegimeOptions(Stream stream, MarketRegimeOptions? options)
    {
        WriteBoolean(stream, options is not null);
        if (options is null)
        {
            return;
        }

        WriteSwingOptions(stream, options.SwingOptions);
        WriteCandleFeatureOptions(stream, options.FeatureOptions);
        WriteInt32(stream, options.TrendConfirmationBars);
        WriteDecimal(stream, options.LowVolatilityEnter);
        WriteDecimal(stream, options.LowVolatilityExit);
        WriteDecimal(stream, options.HighVolatilityExit);
        WriteDecimal(stream, options.HighVolatilityEnter);
    }

    private static void WriteNullableSwingOptions(Stream stream, SwingStructureOptions? options)
    {
        WriteBoolean(stream, options is not null);
        if (options is not null)
        {
            WriteSwingOptions(stream, options);
        }
    }

    private static void WriteSwingOptions(Stream stream, SwingStructureOptions options)
    {
        WriteSwingWindow(stream, options.MicroWindow);
        WriteSwingWindow(stream, options.MinorWindow);
        WriteSwingWindow(stream, options.MajorWindow);
        WriteInt32(stream, (int)options.StructureDegree);
        WriteDecimal(stream, options.EqualTolerance);
        WriteDecimal(stream, options.BreakTolerance);
    }

    private static void WriteSwingWindow(Stream stream, SwingWindow window)
    {
        WriteInt32(stream, window.LeftBars);
        WriteInt32(stream, window.RightBars);
    }

    private static void WriteNullableLiquidityOptions(Stream stream, LiquiditySweepOptions? options)
    {
        WriteBoolean(stream, options is not null);
        if (options is null)
        {
            return;
        }

        WriteSwingOptions(stream, options.SwingOptions);
        WriteDecimal(stream, options.PenetrationTolerance);
        WriteBoolean(stream, options.IncludePreviousDayLevels);
    }

    private static void WriteMetric(Stream stream, ScoringMetricEvidence evidence)
    {
        WriteInt32(stream, (int)evidence.Family);
        WriteString(stream, evidence.Metric);
        WriteInt32(stream, (int)evidence.Status);
        WriteNullableDecimal(stream, evidence.Value);
        WriteString(stream, evidence.UpstreamStatus);
    }

    private static void WriteCandleFeatureOptions(Stream stream, CandleFeatureOptions options)
    {
        WriteInt32(stream, options.AtrPeriod);
        WriteInt32(stream, options.AtrPercentileLookback);
    }

    private static void WriteMapping(Stream stream, ScoreMapping mapping)
    {
        WriteInt32(stream, mapping.Ranges.Count);
        foreach (var range in mapping.Ranges)
        {
            WriteNullableDecimal(stream, range.LowerBound);
            WriteBoolean(stream, range.IncludesLowerBound);
            WriteNullableDecimal(stream, range.UpperBound);
            WriteBoolean(stream, range.IncludesUpperBound);
            WriteInt32(stream, (int)range.Mode);
            WriteDecimal(stream, range.LowerScore);
            WriteDecimal(stream, range.UpperScore);
        }
    }

    private static void WriteNullableDecimal(Stream stream, decimal? value)
    {
        WriteBoolean(stream, value.HasValue);
        if (value.HasValue)
        {
            WriteDecimal(stream, value.Value);
        }
    }

    private static void WriteDecimal(Stream stream, decimal value) =>
        WriteString(stream, value.ToString("G29", CultureInfo.InvariantCulture));

    private static void WriteNullableString(Stream stream, string? value)
    {
        WriteBoolean(stream, value is not null);
        if (value is not null)
        {
            WriteString(stream, value);
        }
    }

    private static void WriteBoolean(Stream stream, bool value) => stream.WriteByte(value ? (byte)1 : (byte)0);

    private static void WriteString(Stream stream, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        WriteInt32(stream, bytes.Length);
        stream.Write(bytes);
    }

    private static void WriteInt32(Stream stream, int value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(bytes, value);
        stream.Write(bytes);
    }

    private static void WriteInt64(Stream stream, long value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(bytes, value);
        stream.Write(bytes);
    }

    private static string Hash(MemoryStream stream) =>
        Convert.ToHexStringLower(SHA256.HashData(stream.ToArray()));
}
