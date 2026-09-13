using TradingBot.Domain;

namespace TradingBot.Analysis;

public static class MultiTimeframeContextBuilder
{
    public static MultiTimeframeContextResult Build(
        IReadOnlyList<TimeframeContextSource> sources,
        MultiTimeframeContextOptions options,
        DateTimeOffset asOfUtc)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(options);
        if (asOfUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("The context as-of timestamp must be UTC.", nameof(asOfUtc));
        }

        return BuildCore(sources, options, asOfUtc, null);
    }

    public static MultiTimeframeContextResult Build(
        IReadOnlyList<TimeframeContextSource> sources,
        MultiTimeframeContextOptions options,
        DateTimeOffset asOfUtc,
        ContextSourceIdentity sourceIdentity)
    {
        ArgumentNullException.ThrowIfNull(sourceIdentity);
        return BuildCore(sources, options, asOfUtc, sourceIdentity);
    }

    private static MultiTimeframeContextResult BuildCore(
        IReadOnlyList<TimeframeContextSource> sources,
        MultiTimeframeContextOptions options,
        DateTimeOffset asOfUtc,
        ContextSourceIdentity? sourceIdentity)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(options);
        if (asOfUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("The context as-of timestamp must be UTC.", nameof(asOfUtc));
        }

        var sourcesByTimeframe = ValidateSources(sources, options, sourceIdentity);
        var slices = options.Timeframes
            .Select(timeframe => sourcesByTimeframe.TryGetValue(timeframe, out var source)
                ? BuildSlice(source, sourceIdentity, asOfUtc)
                : MissingSlice(timeframe, sourceIdentity, asOfUtc))
            .ToArray();
        var relationship = Classify(slices);

        return new MultiTimeframeContextResult(
            options,
            sourceIdentity,
            asOfUtc,
            relationship,
            Array.AsReadOnly(slices));
    }

    private static IReadOnlyDictionary<Timeframe, TimeframeContextSource> ValidateSources(
        IReadOnlyList<TimeframeContextSource> sources,
        MultiTimeframeContextOptions options,
        ContextSourceIdentity? sourceIdentity)
    {
        if (sources.Any(value => value is null))
        {
            throw new ArgumentException("Context sources cannot contain null.", nameof(sources));
        }

        var configured = options.Timeframes.ToHashSet();
        var result = new Dictionary<Timeframe, TimeframeContextSource>();
        foreach (var source in sources)
        {
            if (!configured.Contains(source.Timeframe))
            {
                throw new ArgumentException("Every source timeframe must be configured.", nameof(sources));
            }

            if (!result.TryAdd(source.Timeframe, source))
            {
                throw new ArgumentException("At most one source is allowed per configured timeframe.", nameof(sources));
            }
        }

        var identityCandles = sources.SelectMany(value => value.Candles).ToArray();
        if (sourceIdentity is not null && identityCandles.Any(value =>
                value.Instrument != sourceIdentity.Instrument ||
                value.Provider != sourceIdentity.Provider ||
                !string.Equals(
                    value.SourceVersion,
                    sourceIdentity.SourceVersion,
                    StringComparison.Ordinal)))
        {
            throw new ArgumentException(
                "Every non-empty source must match the explicit source manifest.",
                nameof(sources));
        }

        if (identityCandles.Length > 1)
        {
            var first = identityCandles[0];
            if (identityCandles.Any(value =>
                value.Instrument != first.Instrument ||
                value.Provider != first.Provider ||
                !string.Equals(value.SourceVersion, first.SourceVersion, StringComparison.Ordinal)))
            {
                throw new ArgumentException(
                    "Non-empty timeframe sources must share instrument, provider, and source version.",
                    nameof(sources));
            }
        }

        return result;
    }

    private static TimeframeContextSlice BuildSlice(
        TimeframeContextSource source,
        ContextSourceIdentity? sourceIdentity,
        DateTimeOffset asOfUtc)
    {
        var latestCandle = source.Candles
            .LastOrDefault(value => value.CloseTimeUtc <= asOfUtc);
        var regime = source.Regime?.Points
            .Where(value => value.AvailableAtUtc <= asOfUtc)
            .OrderBy(value => value.AvailableAtUtc)
            .ThenBy(value => value.Source.OpenTimeUtc)
            .LastOrDefault();
        var direction = DirectionOf(regime);
        var status = direction == TimeframeDirectionalState.Missing
            ? TimeframeContextSliceStatus.InsufficientData
            : TimeframeContextSliceStatus.Available;
        var selectedDegree = source.Structure?.Options.StructureDegree;
        var visibleSwings = source.Structure?.Swings
            .Where(value =>
                value.AvailableAtUtc <= asOfUtc &&
                value.Degree == selectedDegree)
            .ToArray() ?? [];
        var latestHigh = LatestSwing(visibleSwings, SwingSide.High);
        var latestLow = LatestSwing(visibleSwings, SwingSide.Low);
        var structureState = source.Structure?.StateTransitions
            .Where(value => value.AvailableAtUtc <= asOfUtc)
            .OrderBy(value => value.AvailableAtUtc)
            .ThenBy(value => value.State)
            .LastOrDefault();
        var structureEvent = source.Structure?.Events
            .Where(value => value.AvailableAtUtc <= asOfUtc)
            .OrderBy(value => value.AvailableAtUtc)
            .ThenBy(value => value.Kind)
            .ThenBy(value => value.Direction)
            .ThenBy(value => value.Target.ConfirmedAtUtc)
            .ThenBy(value => value.Target.OccurredAtUtc)
            .ThenBy(value => value.Target.Side)
            .ThenBy(value => value.Target.Degree)
            .ThenBy(value => value.Target.Price)
            .LastOrDefault();
        var liquidityStates = source.Liquidity?.Events
            .Where(value => value.AvailableAtUtc <= asOfUtc)
            .GroupBy(value => value.LiquidityLevelId)
            .Select(group => group
                .OrderBy(value => value.AvailableAtUtc)
                .ThenBy(value => value.Kind)
                .ThenBy(value => value.State)
                .ThenBy(value => value.LowerBound)
                .ThenBy(value => value.UpperBound)
                .ThenBy(value => value.SourceCount)
                .Last())
            .OrderBy(value => value.LiquidityLevelId)
            .ToArray() ?? [];
        var availability = LatestAvailability(
            latestCandle,
            regime,
            latestHigh,
            latestLow,
            structureState,
            structureEvent,
            liquidityStates);

        return new TimeframeContextSlice(
            source,
            sourceIdentity,
            source.Timeframe,
            asOfUtc,
            status,
            direction,
            availability,
            latestCandle,
            regime,
            latestHigh,
            latestLow,
            structureState,
            structureEvent,
            Array.AsReadOnly(liquidityStates));
    }

    private static SwingPoint? LatestSwing(
        IReadOnlyList<SwingPoint> swings,
        SwingSide side) => swings
        .Where(value => value.Side == side)
        .OrderBy(value => value.AvailableAtUtc)
        .ThenBy(value => value.OccurredAtUtc)
        .ThenBy(value => value.Label)
        .ThenBy(value => value.Price)
        .LastOrDefault();

    private static DateTimeOffset? LatestAvailability(
        Candle? candle,
        MarketRegimePoint? regime,
        SwingPoint? high,
        SwingPoint? low,
        StructureStateTransition? state,
        StructureEvent? structureEvent,
        IReadOnlyList<LiquidityLifecycleEvent> liquidityStates)
    {
        var timestamps = new List<DateTimeOffset>();
        Add(timestamps, candle?.CloseTimeUtc);
        Add(timestamps, regime?.AvailableAtUtc);
        Add(timestamps, high?.AvailableAtUtc);
        Add(timestamps, low?.AvailableAtUtc);
        Add(timestamps, state?.AvailableAtUtc);
        Add(timestamps, structureEvent?.AvailableAtUtc);
        timestamps.AddRange(liquidityStates.Select(value => value.AvailableAtUtc));
        return timestamps.Count == 0 ? null : timestamps.Max();
    }

    private static void Add(ICollection<DateTimeOffset> values, DateTimeOffset? value)
    {
        if (value is not null)
        {
            values.Add(value.Value);
        }
    }

    private static TimeframeDirectionalState DirectionOf(MarketRegimePoint? regime) => regime?.Trend switch
    {
        TrendRegime.BullTrend => TimeframeDirectionalState.Bullish,
        TrendRegime.BearTrend => TimeframeDirectionalState.Bearish,
        TrendRegime.Transition or TrendRegime.Range => TimeframeDirectionalState.Neutral,
        _ => TimeframeDirectionalState.Missing,
    };

    private static MultiTimeframeRelationship Classify(
        IReadOnlyList<TimeframeContextSlice> slices)
    {
        if (slices.Any(value => value.Status == TimeframeContextSliceStatus.InsufficientData))
        {
            return MultiTimeframeRelationship.InsufficientData;
        }

        var hasBullish = slices.Any(value => value.Direction == TimeframeDirectionalState.Bullish);
        var hasBearish = slices.Any(value => value.Direction == TimeframeDirectionalState.Bearish);
        if (hasBullish && hasBearish)
        {
            return MultiTimeframeRelationship.Mixed;
        }

        if (hasBullish)
        {
            return MultiTimeframeRelationship.AlignedBullish;
        }

        return hasBearish
            ? MultiTimeframeRelationship.AlignedBearish
            : MultiTimeframeRelationship.Neutral;
    }

    private static TimeframeContextSlice MissingSlice(
        Timeframe timeframe,
        ContextSourceIdentity? sourceIdentity,
        DateTimeOffset asOfUtc) => new(
            null,
            sourceIdentity,
            timeframe,
            asOfUtc,
            TimeframeContextSliceStatus.InsufficientData,
            TimeframeDirectionalState.Missing,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            Array.AsReadOnly(Array.Empty<LiquidityLifecycleEvent>()));
}
