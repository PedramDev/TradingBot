using TradingBot.Domain;

namespace TradingBot.Analysis;

public static class LiquiditySweepAnalyzer
{
    public static LiquiditySweepResult Analyze(
        IReadOnlyList<Candle> candles,
        LiquiditySweepOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(candles);
        options ??= new LiquiditySweepOptions();
        var structure = SwingStructureAnalyzer.Analyze(candles, options.SwingOptions);
        var levels = new List<LiquidityLevelSnapshot>();
        var events = new List<LiquidityLifecycleEvent>();
        long levelId = 0;

        foreach (var swing in structure.Swings.Where(value =>
                     value.Degree == options.SwingOptions.StructureDegree))
        {
            var kind = swing.Side == SwingSide.High
                ? LiquidityLevelKind.SwingHigh
                : LiquidityLevelKind.SwingLow;
            var side = swing.Side == SwingSide.High
                ? LiquiditySide.High
                : LiquiditySide.Low;
            var level = new LiquidityLevel(
                ++levelId,
                kind,
                side,
                swing.Price,
                swing.Price,
                swing.ConfirmedAtUtc,
                Array.AsReadOnly(new[] { swing }));
            events.Add(new LiquidityLifecycleEvent(
                level.LiquidityLevelId,
                LiquidityEventKind.Created,
                LiquidityLevelState.Active,
                level.AvailableAtUtc,
                level.LowerBound,
                level.UpperBound,
                1));

            var state = LiquidityLevelState.Active;
            DateTimeOffset? terminalAtUtc = null;
            foreach (var candle in candles.Where(value =>
                         value.OpenTimeUtc >= level.AvailableAtUtc &&
                         value.CloseTimeUtc > level.AvailableAtUtc))
            {
                var terminalKind = ClassifyTerminal(level, candle, options.PenetrationTolerance);
                if (terminalKind is null)
                {
                    continue;
                }

                state = terminalKind == LiquidityEventKind.Broken
                    ? LiquidityLevelState.Broken
                    : LiquidityLevelState.Swept;
                terminalAtUtc = candle.CloseTimeUtc;
                events.Add(new LiquidityLifecycleEvent(
                    level.LiquidityLevelId,
                    terminalKind.Value,
                    state,
                    candle.CloseTimeUtc,
                    level.LowerBound,
                    level.UpperBound,
                    1));
                break;
            }

            levels.Add(new LiquidityLevelSnapshot(level, state, terminalAtUtc));
        }

        var previousBySide = new Dictionary<SwingSide, SwingPoint>();
        var activePoolIndexBySide = new Dictionary<SwingSide, int>();
        foreach (var swing in structure.Swings.Where(value =>
                     value.Degree == options.SwingOptions.StructureDegree))
        {
            previousBySide.TryGetValue(swing.Side, out var prior);
            var isEqual = swing.Label is SwingLabel.EqualHigh or SwingLabel.EqualLow;
            if (isEqual && prior is not null)
            {
                if (activePoolIndexBySide.TryGetValue(swing.Side, out var poolIndex) &&
                    levels[poolIndex].Level.SourceSwings[^1] == prior)
                {
                    var activePool = levels[poolIndex];
                    var terminalCandle = candles.FirstOrDefault(value =>
                    {
                        if (value.CloseTimeUtc <= prior.ConfirmedAtUtc ||
                            value.CloseTimeUtc >= swing.ConfirmedAtUtc)
                        {
                            return false;
                        }

                        return ClassifyTerminal(
                            activePool.Level,
                            value,
                            options.PenetrationTolerance) is not null;
                    });
                    if (terminalCandle is not null)
                    {
                        var terminalKind = ClassifyTerminal(
                            activePool.Level,
                            terminalCandle,
                            options.PenetrationTolerance)!.Value;
                        var terminalState = terminalKind == LiquidityEventKind.Broken
                            ? LiquidityLevelState.Broken
                            : LiquidityLevelState.Swept;
                        levels[poolIndex] = activePool with
                        {
                            State = terminalState,
                            TerminalAtUtc = terminalCandle.CloseTimeUtc,
                        };
                        events.Add(new LiquidityLifecycleEvent(
                            activePool.Level.LiquidityLevelId,
                            terminalKind,
                            terminalState,
                            terminalCandle.CloseTimeUtc,
                            activePool.Level.LowerBound,
                            activePool.Level.UpperBound,
                            activePool.Level.SourceSwings.Count));
                        activePoolIndexBySide.Remove(swing.Side);
                    }
                    else
                    {
                        var existing = levels[poolIndex];
                        var extendedSources = Array.AsReadOnly(
                            existing.Level.SourceSwings.Append(swing).ToArray());
                        var extendedLevel = existing.Level with
                        {
                            LowerBound = Math.Min(existing.Level.LowerBound, swing.Price),
                            UpperBound = Math.Max(existing.Level.UpperBound, swing.Price),
                            SourceSwings = extendedSources,
                        };
                        levels[poolIndex] = existing with { Level = extendedLevel };
                        events.Add(new LiquidityLifecycleEvent(
                            extendedLevel.LiquidityLevelId,
                            LiquidityEventKind.Extended,
                            LiquidityLevelState.Active,
                            swing.ConfirmedAtUtc,
                            extendedLevel.LowerBound,
                            extendedLevel.UpperBound,
                            extendedSources.Count));
                        previousBySide[swing.Side] = swing;
                        continue;
                    }
                }

                var sources = Array.AsReadOnly(new[] { prior, swing });
                var lowerBound = Math.Min(prior.Price, swing.Price);
                var upperBound = Math.Max(prior.Price, swing.Price);
                var level = new LiquidityLevel(
                    ++levelId,
                    swing.Side == SwingSide.High
                        ? LiquidityLevelKind.EqualHighPool
                        : LiquidityLevelKind.EqualLowPool,
                    swing.Side == SwingSide.High ? LiquiditySide.High : LiquiditySide.Low,
                    lowerBound,
                    upperBound,
                    swing.ConfirmedAtUtc,
                    sources);
                levels.Add(new LiquidityLevelSnapshot(level, LiquidityLevelState.Active, null));
                events.Add(new LiquidityLifecycleEvent(
                    level.LiquidityLevelId,
                    LiquidityEventKind.Created,
                    LiquidityLevelState.Active,
                    level.AvailableAtUtc,
                    lowerBound,
                    upperBound,
                    sources.Count));
                activePoolIndexBySide[swing.Side] = levels.Count - 1;
            }

            previousBySide[swing.Side] = swing;
        }

        for (var index = 0; index < levels.Count; index++)
        {
            var snapshot = levels[index];
            if (snapshot.Level.Kind is not (
                    LiquidityLevelKind.EqualHighPool or LiquidityLevelKind.EqualLowPool) ||
                snapshot.State != LiquidityLevelState.Active)
            {
                continue;
            }

            var lifecycleStart = snapshot.Level.SourceSwings[^1].ConfirmedAtUtc;
            foreach (var candle in candles.Where(value =>
                         value.OpenTimeUtc >= lifecycleStart &&
                         value.CloseTimeUtc > lifecycleStart))
            {
                var terminalKind = ClassifyTerminal(
                    snapshot.Level,
                    candle,
                    options.PenetrationTolerance);
                if (terminalKind is null)
                {
                    continue;
                }

                var state = terminalKind == LiquidityEventKind.Broken
                    ? LiquidityLevelState.Broken
                    : LiquidityLevelState.Swept;
                levels[index] = snapshot with
                {
                    State = state,
                    TerminalAtUtc = candle.CloseTimeUtc,
                };
                events.Add(new LiquidityLifecycleEvent(
                    snapshot.Level.LiquidityLevelId,
                    terminalKind.Value,
                    state,
                    candle.CloseTimeUtc,
                    snapshot.Level.LowerBound,
                    snapshot.Level.UpperBound,
                    snapshot.Level.SourceSwings.Count));
                break;
            }
        }

        if (options.IncludePreviousDayLevels && candles.Count > 0)
        {
            var interval = candles[0].CloseTimeUtc - candles[0].OpenTimeUtc;
            var day = TimeSpan.FromDays(1);
            if (day.Ticks % interval.Ticks == 0)
            {
                var first = candles[0].OpenTimeUtc;
                var dayStart = new DateTimeOffset(
                    first.Year,
                    first.Month,
                    first.Day,
                    0,
                    0,
                    0,
                    TimeSpan.Zero);
                while (dayStart.AddDays(1) <= candles[^1].CloseTimeUtc)
                {
                    var dayEnd = dayStart.AddDays(1);
                    var dayCandles = candles.Where(value =>
                            value.OpenTimeUtc >= dayStart && value.CloseTimeUtc <= dayEnd)
                        .ToArray();
                    if (dayCandles.Length == day.Ticks / interval.Ticks &&
                        dayCandles[0].OpenTimeUtc == dayStart &&
                        dayCandles[^1].CloseTimeUtc == dayEnd)
                    {
                        AddPreviousDayLevel(
                            LiquidityLevelKind.PreviousDayHigh,
                            LiquiditySide.High,
                            dayCandles.Max(value => value.High),
                            dayStart,
                            dayEnd,
                            dayCandles.Length,
                            ref levelId,
                            levels,
                            events);
                        AddPreviousDayLevel(
                            LiquidityLevelKind.PreviousDayLow,
                            LiquiditySide.Low,
                            dayCandles.Min(value => value.Low),
                            dayStart,
                            dayEnd,
                            dayCandles.Length,
                            ref levelId,
                            levels,
                            events);
                    }

                    dayStart = dayEnd;
                }
            }
        }

        for (var index = 0; index < levels.Count; index++)
        {
            var snapshot = levels[index];
            if (snapshot.Level.Kind is not (
                    LiquidityLevelKind.PreviousDayHigh or LiquidityLevelKind.PreviousDayLow))
            {
                continue;
            }

            foreach (var candle in candles.Where(value =>
                         value.OpenTimeUtc >= snapshot.Level.AvailableAtUtc &&
                         value.CloseTimeUtc > snapshot.Level.AvailableAtUtc))
            {
                var terminalKind = ClassifyTerminal(
                    snapshot.Level,
                    candle,
                    options.PenetrationTolerance);
                if (terminalKind is null)
                {
                    continue;
                }

                var state = terminalKind == LiquidityEventKind.Broken
                    ? LiquidityLevelState.Broken
                    : LiquidityLevelState.Swept;
                levels[index] = snapshot with
                {
                    State = state,
                    TerminalAtUtc = candle.CloseTimeUtc,
                };
                events.Add(new LiquidityLifecycleEvent(
                    snapshot.Level.LiquidityLevelId,
                    terminalKind.Value,
                    state,
                    candle.CloseTimeUtc,
                    snapshot.Level.LowerBound,
                    snapshot.Level.UpperBound,
                    snapshot.Level.SourceCandleCount));
                break;
            }
        }

        var orderedLevels = levels
            .OrderBy(value => value.Level.CreatedAtUtc)
            .ThenBy(value => value.Level.Kind)
            .ThenBy(value => value.Level.SourceSwings.FirstOrDefault()?.OccurredAtUtc)
            .ThenBy(value => value.Level.LowerBound)
            .ThenBy(value => value.Level.UpperBound)
            .ToArray();
        var idMap = orderedLevels
            .Select((value, index) => (value.Level.LiquidityLevelId, NewId: (long)index + 1))
            .ToDictionary(value => value.LiquidityLevelId, value => value.NewId);
        var normalizedLevels = orderedLevels
            .Select(value => value with
            {
                Level = value.Level with
                {
                    LiquidityLevelId = idMap[value.Level.LiquidityLevelId],
                },
            })
            .ToArray();
        var normalizedEvents = events
            .Select(value => value with
            {
                LiquidityLevelId = idMap[value.LiquidityLevelId],
            })
            .OrderBy(value => value.AvailableAtUtc)
            .ThenBy(value => value.LiquidityLevelId)
            .ThenBy(value => value.Kind)
            .ToArray();

        return new LiquiditySweepResult(
            options,
            Array.AsReadOnly(normalizedLevels),
            Array.AsReadOnly(normalizedEvents));
    }

    private static void AddPreviousDayLevel(
        LiquidityLevelKind kind,
        LiquiditySide side,
        decimal price,
        DateTimeOffset sourceDayStartUtc,
        DateTimeOffset availableAtUtc,
        int sourceCandleCount,
        ref long levelId,
        ICollection<LiquidityLevelSnapshot> levels,
        ICollection<LiquidityLifecycleEvent> events)
    {
        var level = new LiquidityLevel(
            ++levelId,
            kind,
            side,
            price,
            price,
            availableAtUtc,
            Array.AsReadOnly(Array.Empty<SwingPoint>()))
        {
            SourceDayStartUtc = sourceDayStartUtc,
            SourceDayEndUtc = availableAtUtc,
            SourceCandleCount = sourceCandleCount,
        };
        levels.Add(new LiquidityLevelSnapshot(level, LiquidityLevelState.Active, null));
        events.Add(new LiquidityLifecycleEvent(
            level.LiquidityLevelId,
            LiquidityEventKind.Created,
            LiquidityLevelState.Active,
            availableAtUtc,
            price,
            price,
            sourceCandleCount));
    }

    private static LiquidityEventKind? ClassifyTerminal(
        LiquidityLevel level,
        Candle candle,
        decimal tolerance)
    {
        if (level.Side == LiquiditySide.High)
        {
            if (IsAboveByMoreThan(candle.Close, level.UpperBound, tolerance))
            {
                return LiquidityEventKind.Broken;
            }

            return IsAboveByMoreThan(candle.High, level.UpperBound, tolerance) &&
                   candle.Close < level.LowerBound
                ? LiquidityEventKind.Swept
                : null;
        }

        if (IsBelowByMoreThan(candle.Close, level.LowerBound, tolerance))
        {
            return LiquidityEventKind.Broken;
        }

        return IsBelowByMoreThan(candle.Low, level.LowerBound, tolerance) &&
               candle.Close > level.UpperBound
            ? LiquidityEventKind.Swept
            : null;
    }

    private static bool IsAboveByMoreThan(decimal value, decimal reference, decimal tolerance) =>
        value > reference && value - reference > tolerance;

    private static bool IsBelowByMoreThan(decimal value, decimal reference, decimal tolerance) =>
        value < reference && reference - value > tolerance;
}
