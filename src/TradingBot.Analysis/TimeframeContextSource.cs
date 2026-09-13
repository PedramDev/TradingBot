using TradingBot.Domain;

namespace TradingBot.Analysis;

public sealed class TimeframeContextSource
{
    public TimeframeContextSource(
        Timeframe timeframe,
        IReadOnlyList<Candle> candles,
        MarketRegimeSeries? regime = null,
        SwingStructureResult? structure = null,
        LiquiditySweepResult? liquidity = null)
    {
        ArgumentNullException.ThrowIfNull(candles);
        ValidateTimeframe(timeframe, candles, regime, structure, liquidity);

        Timeframe = timeframe;
        Candles = Array.AsReadOnly(candles.ToArray());
        Regime = regime;
        Structure = structure;
        Liquidity = liquidity;
    }

    public Timeframe Timeframe { get; }

    public IReadOnlyList<Candle> Candles { get; }

    public MarketRegimeSeries? Regime { get; }

    public SwingStructureResult? Structure { get; }

    public LiquiditySweepResult? Liquidity { get; }

    private static void ValidateTimeframe(
        Timeframe timeframe,
        IReadOnlyList<Candle> candles,
        MarketRegimeSeries? regime,
        SwingStructureResult? structure,
        LiquiditySweepResult? liquidity)
    {
        if (candles.Any(value => value.Timeframe != timeframe) ||
            regime?.Points.Any(value => value.Source.Timeframe != timeframe) == true ||
            structure?.Swings.Any(value => value.Source.Timeframe != timeframe) == true ||
            structure?.Events.Any(value => value.Trigger.Timeframe != timeframe) == true ||
            liquidity?.Levels.SelectMany(value => value.Level.SourceSwings)
                .Any(value => value.Source.Timeframe != timeframe) == true)
        {
            throw new ArgumentException("Every canonical source object must match the declared timeframe.");
        }

        var candleSet = candles.ToHashSet();
        var closeTimes = candles.Select(value => value.CloseTimeUtc).ToHashSet();
        if (regime?.Points.Any(value => !candleSet.Contains(value.Source)) == true ||
            structure?.Swings.Any(value =>
                !candleSet.Contains(value.Source) ||
                !closeTimes.Contains(value.AvailableAtUtc)) == true ||
            structure?.StateTransitions.Any(value => !closeTimes.Contains(value.AvailableAtUtc)) == true ||
            structure?.Events.Any(value =>
                !candleSet.Contains(value.Trigger) ||
                !structure.Swings.Contains(value.Target) ||
                !candleSet.Contains(value.Target.Source) ||
                value.Target.AvailableAtUtc > value.AvailableAtUtc) == true ||
            liquidity?.Levels.SelectMany(value => value.Level.SourceSwings)
                .Any(value =>
                    !candleSet.Contains(value.Source) ||
                    !closeTimes.Contains(value.AvailableAtUtc)) == true ||
            liquidity?.Events.Any(value => !closeTimes.Contains(value.AvailableAtUtc)) == true ||
            !HasCoherentLiquidityLifecycle(liquidity))
        {
            throw new ArgumentException(
                "Canonical derived outputs must reference the declared candle stream.");
        }

        for (var index = 1; index < candles.Count; index++)
        {
            if (candles[index].CloseTimeUtc <= candles[index - 1].CloseTimeUtc)
            {
                throw new ArgumentException("Canonical source candles must be strictly chronological.", nameof(candles));
            }
        }
    }

    private static bool HasCoherentLiquidityLifecycle(LiquiditySweepResult? liquidity)
    {
        if (liquidity is null)
        {
            return true;
        }

        var levels = liquidity.Levels
            .GroupBy(value => value.Level.LiquidityLevelId)
            .ToArray();
        if (levels.Any(value => value.Count() != 1))
        {
            return false;
        }

        var snapshotById = levels.ToDictionary(
            value => value.Key,
            value => value.Single());
        if (liquidity.Events.Any(value =>
                !snapshotById.TryGetValue(value.LiquidityLevelId, out var snapshot) ||
                value.AvailableAtUtc < snapshot.Level.AvailableAtUtc))
        {
            return false;
        }

        foreach (var snapshot in snapshotById.Values)
        {
            var level = snapshot.Level;
            var events = liquidity.Events
                .Where(value => value.LiquidityLevelId == level.LiquidityLevelId)
                .OrderBy(value => value.AvailableAtUtc)
                .ThenBy(value => value.Kind)
                .ToArray();
            var first = events.FirstOrDefault();
            var initial = InitialGeometry(level);
            if (first is null ||
                initial is null ||
                first.Kind != LiquidityEventKind.Created ||
                first.State != LiquidityLevelState.Active ||
                first.AvailableAtUtc != level.AvailableAtUtc ||
                first.LowerBound != initial.Value.LowerBound ||
                first.UpperBound != initial.Value.UpperBound ||
                first.SourceCount != initial.Value.SourceCount)
            {
                return false;
            }

            var lowerBound = first.LowerBound;
            var upperBound = first.UpperBound;
            var sourceCount = first.SourceCount;
            LiquidityLifecycleEvent? terminal = null;
            foreach (var lifecycleEvent in events.Skip(1))
            {
                if (terminal is not null ||
                    lifecycleEvent.Kind == LiquidityEventKind.Created)
                {
                    return false;
                }

                if (lifecycleEvent.Kind == LiquidityEventKind.Extended)
                {
                    if (level.Kind is not (
                            LiquidityLevelKind.EqualHighPool or LiquidityLevelKind.EqualLowPool) ||
                        lifecycleEvent.State != LiquidityLevelState.Active ||
                        lifecycleEvent.SourceCount != sourceCount + 1 ||
                        lifecycleEvent.SourceCount > level.SourceSwings.Count)
                    {
                        return false;
                    }

                    var sources = level.SourceSwings.Take(lifecycleEvent.SourceCount).ToArray();
                    lowerBound = sources.Min(value => value.Price);
                    upperBound = sources.Max(value => value.Price);
                    sourceCount = sources.Length;
                    if (lifecycleEvent.LowerBound != lowerBound ||
                        lifecycleEvent.UpperBound != upperBound ||
                        lifecycleEvent.AvailableAtUtc != sources[^1].AvailableAtUtc)
                    {
                        return false;
                    }

                    continue;
                }

                var expectedState = lifecycleEvent.Kind switch
                {
                    LiquidityEventKind.Swept => LiquidityLevelState.Swept,
                    LiquidityEventKind.Broken => LiquidityLevelState.Broken,
                    _ => (LiquidityLevelState?)null,
                };
                if (expectedState is null ||
                    lifecycleEvent.State != expectedState ||
                    lifecycleEvent.LowerBound != lowerBound ||
                    lifecycleEvent.UpperBound != upperBound ||
                    lifecycleEvent.SourceCount != sourceCount)
                {
                    return false;
                }

                terminal = lifecycleEvent;
            }

            if (terminal is null)
            {
                if (snapshot.State != LiquidityLevelState.Active || snapshot.TerminalAtUtc is not null)
                {
                    return false;
                }
            }
            else if (snapshot.State != terminal.State ||
                     snapshot.TerminalAtUtc != terminal.AvailableAtUtc)
            {
                return false;
            }
        }

        return true;
    }

    private static (decimal LowerBound, decimal UpperBound, int SourceCount)? InitialGeometry(
        LiquidityLevel level)
    {
        if (level.Kind is LiquidityLevelKind.SwingHigh or LiquidityLevelKind.SwingLow)
        {
            if (level.SourceSwings.Count != 1)
            {
                return null;
            }

            var price = level.SourceSwings[0].Price;
            return (price, price, 1);
        }

        if (level.Kind is LiquidityLevelKind.EqualHighPool or LiquidityLevelKind.EqualLowPool)
        {
            if (level.SourceSwings.Count < 2)
            {
                return null;
            }

            var initial = level.SourceSwings.Take(2).ToArray();
            return (
                initial.Min(value => value.Price),
                initial.Max(value => value.Price),
                initial.Length);
        }

        if (level.Kind is LiquidityLevelKind.PreviousDayHigh or LiquidityLevelKind.PreviousDayLow &&
            level.SourceSwings.Count == 0 &&
            level.SourceCandleCount > 0)
        {
            return (level.LowerBound, level.UpperBound, level.SourceCandleCount);
        }

        return null;
    }
}
