using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.Strategy;

internal static class CanonicalSetupIdentity
{
    public static string ConfigurationFingerprint(SetupDetectionOptions options)
    {
        var encoder = new CanonicalEncoder();
        encoder.WriteString("P12.CONFIG.V1");
        encoder.WriteString(SetupDetectionResult.CurrentDefinitionVersion);
        encoder.WriteInt32(options.Timeframe.Minutes);
        encoder.WriteInt32(options.MaxWatchingBars);
        return encoder.Sha256Hex();
    }

    public static SetupId SetupId(
        SupplyDemandZone zone,
        SupplyDemandResult supplyDemand,
        SetupFamily family,
        SetupDirection direction,
        SetupDetectionOptions options,
        string zoneFreshnessDefinitionVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(zoneFreshnessDefinitionVersion);
        var encoder = new CanonicalEncoder();
        encoder.WriteString("P12.SETUP_ID.V1");
        WriteSourceIdentity(encoder, zone.Departure);
        encoder.WriteInt32(options.Timeframe.Minutes);
        encoder.WriteString(supplyDemand.CandleFeatureDefinitionVersion);
        encoder.WriteString(supplyDemand.DefinitionVersion);
        encoder.WriteString(zoneFreshnessDefinitionVersion);
        WriteSupplyDemandOptions(encoder, supplyDemand.Options);
        WriteZone(encoder, zone);
        encoder.WriteInt32((int)family);
        encoder.WriteInt32((int)direction);
        encoder.WriteString(SetupDetectionResult.CurrentDefinitionVersion);
        encoder.WriteString(options.ConfigurationFingerprint);
        return new SetupId(encoder.Sha256Hex());
    }

    private static void WriteSupplyDemandOptions(CanonicalEncoder encoder, SupplyDemandOptions options)
    {
        encoder.WriteInt32(options.FeatureOptions.AtrPeriod);
        encoder.WriteInt32(options.FeatureOptions.AtrPercentileLookback);
        encoder.WriteInt32(options.MaximumBaseCandles);
        encoder.WriteDecimal(options.BaseMaxRangeAtr);
        encoder.WriteDecimal(options.BaseMaxBodyRange);
        encoder.WriteDecimal(options.LegMinBodyAtr);
    }

    private static void WriteZone(CanonicalEncoder encoder, SupplyDemandZone zone)
    {
        encoder.WriteInt32((int)zone.Type);
        encoder.WriteInt32((int)zone.Pattern);
        WriteCandle(encoder, zone.Arrival);
        encoder.WriteInt32(zone.BaseCandles.Count);
        foreach (var candle in zone.BaseCandles)
        {
            WriteCandle(encoder, candle);
        }

        WriteCandle(encoder, zone.Departure);
        encoder.WriteDecimal(zone.Proximal);
        encoder.WriteDecimal(zone.Distal);
        encoder.WriteDecimal(zone.DepartureQuality.BodyAtr);
        encoder.WriteDecimal(zone.DepartureQuality.RangeAtr);
        encoder.WriteDecimal(zone.DepartureQuality.CloseBeyondBaseAtr);
        encoder.WriteDecimal(zone.ZoneWidthAtr);
    }

    private static void WriteCandle(CanonicalEncoder encoder, Candle candle)
    {
        WriteSourceIdentity(encoder, candle);
        encoder.WriteInt32(candle.Timeframe.Minutes);
        encoder.WriteInt64(candle.OpenTimeUtc.UtcTicks);
        encoder.WriteInt64(candle.CloseTimeUtc.UtcTicks);
        encoder.WriteDecimal(candle.Open);
        encoder.WriteDecimal(candle.High);
        encoder.WriteDecimal(candle.Low);
        encoder.WriteDecimal(candle.Close);
        encoder.WriteDecimal(candle.Volume);
    }

    private static void WriteSourceIdentity(CanonicalEncoder encoder, Candle candle)
    {
        encoder.WriteString(candle.Provider.Value);
        encoder.WriteNullableString(candle.SourceVersion);
        encoder.WriteString(candle.Instrument.Venue);
        encoder.WriteString(candle.Instrument.Symbol);
        encoder.WriteString(candle.Instrument.BaseAsset);
        encoder.WriteString(candle.Instrument.QuoteAsset);
        encoder.WriteString(candle.Instrument.InstrumentType);
    }

    private sealed class CanonicalEncoder
    {
        private readonly MemoryStream stream = new();

        public void WriteInt32(int value)
        {
            Span<byte> buffer = stackalloc byte[sizeof(int)];
            BinaryPrimitives.WriteInt32BigEndian(buffer, value);
            stream.Write(buffer);
        }

        public void WriteInt64(long value)
        {
            Span<byte> buffer = stackalloc byte[sizeof(long)];
            BinaryPrimitives.WriteInt64BigEndian(buffer, value);
            stream.Write(buffer);
        }

        public void WriteDecimal(decimal value)
        {
            WriteString(value.ToString("G29", CultureInfo.InvariantCulture));
        }

        public void WriteString(string value)
        {
            ArgumentNullException.ThrowIfNull(value);
            var bytes = Encoding.UTF8.GetBytes(value);
            WriteInt32(bytes.Length);
            stream.Write(bytes);
        }

        public void WriteNullableString(string? value)
        {
            if (value is null)
            {
                WriteInt32(-1);
                return;
            }

            WriteString(value);
        }

        public string Sha256Hex() => Convert.ToHexString(SHA256.HashData(stream.ToArray())).ToLowerInvariant();
    }
}
