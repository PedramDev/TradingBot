using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace TradingBot.Strategy;

internal static class CanonicalTradePlanIdentity
{
    private const string ConfigurationSchema = "P14.CONFIGURATION.BINARY.V1";
    private const string SizingInputSchema = "P14.SIZING_INPUT.BINARY.V1";
    private const string EffectiveInputSchema = "P14.EFFECTIVE_INPUT.BINARY.V1";
    private const string PlanIdSchema = "P14.PLAN_ID.BINARY.V1";

    public static string ConfigurationFingerprint(TradePlanOptions options)
    {
        using var stream = new MemoryStream();
        WriteString(stream, ConfigurationSchema);
        WriteString(stream, TradePlanEvaluationResult.CurrentDefinitionVersion);
        WriteDecimal(stream, options.StopBufferPrice);
        WriteDecimal(stream, options.TargetRMultiple);
        WriteDecimal(stream, options.MinimumGrossRR);
        return Hash(stream);
    }

    public static string SizingInputFingerprint(TradePlanSizingInput input)
    {
        using var stream = new MemoryStream();
        WriteString(stream, SizingInputSchema);
        WriteDecimal(stream, input.RiskCapital);
        WriteDecimal(stream, input.RiskValuePerPriceUnitPerQuantity);
        WriteNullableDecimal(stream, input.QuantityStep);
        return Hash(stream);
    }

    public static string EffectiveFingerprint(
        TradePlanOptions options,
        TradePlanSizingInput input)
    {
        using var stream = new MemoryStream();
        WriteString(stream, EffectiveInputSchema);
        WriteString(stream, TradePlanEvaluationResult.CurrentDefinitionVersion);
        WriteString(stream, options.ConfigurationFingerprint);
        WriteString(stream, input.InputFingerprint);
        return Hash(stream);
    }

    public static PlanId PlanId(
        StrategyDecision decision,
        TradePlanOptions options,
        TradePlanSizingInput input,
        string effectiveFingerprint,
        decimal entryPrice,
        decimal zoneDistalPrice,
        decimal stopPrice,
        decimal riskDistance,
        decimal targetPrice,
        decimal rewardDistance,
        decimal grossRR,
        decimal perUnitRisk,
        decimal rawQuantity,
        decimal quantity)
    {
        using var stream = new MemoryStream();
        WriteString(stream, PlanIdSchema);
        WriteString(stream, TradePlanEvaluationResult.CurrentDefinitionVersion);
        WriteString(stream, decision.DecisionId.Value);
        WriteString(stream, decision.SetupId.Value);
        WriteInt64(stream, decision.DecisionTimestamp.UtcTicks);
        WriteInt32(stream, (int)decision.SetupDirection);
        WriteString(stream, decision.Instrument.Venue);
        WriteString(stream, decision.Instrument.Symbol);
        WriteString(stream, decision.Instrument.BaseAsset);
        WriteString(stream, decision.Instrument.QuoteAsset);
        WriteString(stream, decision.Instrument.InstrumentType);
        WriteString(stream, decision.Provider.Value);
        WriteNullableString(stream, decision.SourceVersion);
        WriteInt32(stream, decision.EntryTimeframe.Minutes);
        WriteString(stream, decision.DefinitionVersion);
        WriteString(stream, decision.ConfigurationFingerprint);
        WriteString(stream, options.ConfigurationFingerprint);
        WriteString(stream, input.InputFingerprint);
        WriteString(stream, effectiveFingerprint);
        WriteInt32(stream, (int)TradeEntryModel.DecisionClose);
        WriteInt32(stream, (int)TradeStopModel.ZoneDistalWithAbsoluteBuffer);
        WriteInt32(stream, (int)TradeTargetModel.FixedR);
        WriteDecimal(stream, entryPrice);
        WriteDecimal(stream, zoneDistalPrice);
        WriteDecimal(stream, options.StopBufferPrice);
        WriteDecimal(stream, stopPrice);
        WriteDecimal(stream, riskDistance);
        WriteDecimal(stream, options.TargetRMultiple);
        WriteDecimal(stream, targetPrice);
        WriteDecimal(stream, rewardDistance);
        WriteDecimal(stream, grossRR);
        WriteDecimal(stream, options.MinimumGrossRR);
        WriteDecimal(stream, input.RiskCapital);
        WriteDecimal(stream, input.RiskValuePerPriceUnitPerQuantity);
        WriteDecimal(stream, perUnitRisk);
        WriteDecimal(stream, rawQuantity);
        WriteNullableDecimal(stream, input.QuantityStep);
        WriteDecimal(stream, quantity);
        return new PlanId(Hash(stream));
    }

    private static void WriteNullableString(Stream stream, string? value)
    {
        WriteBoolean(stream, value is not null);
        if (value is not null)
        {
            WriteString(stream, value);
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

    private static void WriteString(Stream stream, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        WriteInt32(stream, bytes.Length);
        stream.Write(bytes);
    }

    private static void WriteBoolean(Stream stream, bool value) =>
        stream.WriteByte(value ? (byte)1 : (byte)0);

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
        Convert.ToHexStringLower(SHA256.HashData(stream.GetBuffer().AsSpan(0, checked((int)stream.Length))));
}
