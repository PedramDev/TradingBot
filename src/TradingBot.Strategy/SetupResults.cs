using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.Strategy;

public sealed record SetupCandidate
{
    internal SetupCandidate(
        SetupId setupId,
        SetupFamily family,
        SetupDirection direction,
        SupplyDemandZone zone,
        Timeframe timeframe,
        DateTimeOffset createdAtUtc)
    {
        SetupId = setupId;
        Family = family;
        Direction = direction;
        Zone = zone;
        Timeframe = timeframe;
        CreatedAtUtc = createdAtUtc;
    }

    public SetupId SetupId { get; }

    public SetupFamily Family { get; }

    public SetupDirection Direction { get; }

    public SupplyDemandZone Zone { get; }

    public Timeframe Timeframe { get; }

    public DateTimeOffset CreatedAtUtc { get; }
}

public sealed record SetupEvidence
{
    internal SetupEvidence(
        SupplyDemandZone zone,
        ZoneFreshnessEvent? freshnessEvent,
        Candle sourceCandle,
        DateTimeOffset availableAtUtc,
        SupplyDemandResult supplyDemand,
        SetupDetectionOptions setupDetectionOptions)
    {
        Zone = zone;
        FreshnessEvent = freshnessEvent;
        SourceCandle = sourceCandle;
        AvailableAtUtc = availableAtUtc;
        SupplyDemandOptions = supplyDemand.Options;
        SetupDetectionOptions = setupDetectionOptions;
    }

    public SupplyDemandZone Zone { get; }

    public ZoneFreshnessEvent? FreshnessEvent { get; }

    public Candle SourceCandle { get; }

    public DateTimeOffset AvailableAtUtc { get; }

    public Instrument Instrument => SourceCandle.Instrument;

    public DataProviderId Provider => SourceCandle.Provider;

    public string? SourceVersion => SourceCandle.SourceVersion;

    public Timeframe Timeframe => SourceCandle.Timeframe;

    public string CandleFeatureDefinitionVersion => CandleFeatureSeries.CurrentDefinitionVersion;

    public string SupplyDemandDefinitionVersion => SupplyDemandResult.CurrentDefinitionVersion;

    public string ZoneFreshnessDefinitionVersion => ZoneFreshnessResult.CurrentDefinitionVersion;

    public string SetupDetectionDefinitionVersion => SetupDetectionResult.CurrentDefinitionVersion;

    public SupplyDemandOptions SupplyDemandOptions { get; }

    public SetupDetectionOptions SetupDetectionOptions { get; }

    public string ConfigurationFingerprint => SetupDetectionOptions.ConfigurationFingerprint;
}

public sealed record SetupLifecycleEvent
{
    internal SetupLifecycleEvent(
        SetupCandidate setup,
        SetupEventKind kind,
        SetupState state,
        SetupEvidence evidence)
    {
        Setup = setup;
        Kind = kind;
        State = state;
        Evidence = evidence;
    }

    public SetupCandidate Setup { get; }

    public SetupEventKind Kind { get; }

    public SetupState State { get; }

    public SetupEvidence Evidence { get; }

    public DateTimeOffset AvailableAtUtc => Evidence.AvailableAtUtc;
}

public sealed record SetupSnapshot
{
    internal SetupSnapshot(
        SetupCandidate setup,
        SetupState state,
        int watchingBarsObserved,
        DateTimeOffset? terminalAtUtc)
    {
        Setup = setup;
        State = state;
        WatchingBarsObserved = watchingBarsObserved;
        TerminalAtUtc = terminalAtUtc;
    }

    public SetupCandidate Setup { get; }

    public SetupState State { get; }

    public int WatchingBarsObserved { get; }

    public DateTimeOffset? TerminalAtUtc { get; }
}

public sealed class SetupDetectionResult
{
    internal SetupDetectionResult(
        SetupDetectionOptions options,
        SupplyDemandOptions supplyDemandOptions,
        IReadOnlyList<SetupSnapshot> setups,
        IReadOnlyList<SetupLifecycleEvent> events)
    {
        Options = options;
        SupplyDemandOptions = supplyDemandOptions;
        Setups = setups;
        Events = events;
    }

    public const string CurrentDefinitionVersion = "P12.SETUP_DETECTION.V1";

    public string DefinitionVersion => CurrentDefinitionVersion;

    public string CandleFeatureDefinitionVersion => CandleFeatureSeries.CurrentDefinitionVersion;

    public string SupplyDemandDefinitionVersion => SupplyDemandResult.CurrentDefinitionVersion;

    public string ZoneFreshnessDefinitionVersion => ZoneFreshnessResult.CurrentDefinitionVersion;

    public SetupDetectionOptions Options { get; }

    public SupplyDemandOptions SupplyDemandOptions { get; }

    public IReadOnlyList<SetupSnapshot> Setups { get; }

    public IReadOnlyList<SetupLifecycleEvent> Events { get; }
}
