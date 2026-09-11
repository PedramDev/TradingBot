using TradingBot.Domain;

namespace TradingBot.Analysis;

public static class SwingStructureAnalyzer
{
    private static readonly SwingDegree[] DegreeOrder =
        [SwingDegree.Micro, SwingDegree.Minor, SwingDegree.Major];

    public static SwingStructureResult Analyze(
        IReadOnlyList<Candle> candles,
        SwingStructureOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(candles);
        options ??= new SwingStructureOptions();
        CandleSeriesValidator.Validate(candles, nameof(candles));

        var swings = new List<SwingPoint>();
        var transitions = new List<StructureStateTransition>();
        var events = new List<StructureEvent>();
        var previousBySideAndDegree = new Dictionary<(SwingDegree, SwingSide), SwingPoint>();
        SwingPoint? latestStructureHigh = null;
        SwingPoint? latestStructureLow = null;
        SwingPoint? consumedHigh = null;
        SwingPoint? consumedLow = null;
        var latestHighLabel = SwingLabel.Unclassified;
        var latestLowLabel = SwingLabel.Unclassified;
        var trend = StructureTrend.Indeterminate;

        for (var confirmationIndex = 0; confirmationIndex < candles.Count; confirmationIndex++)
        {
            var trendBeforeConfirmation = trend;

            foreach (var degree in DegreeOrder)
            {
                var window = options.WindowFor(degree);
                var candidateIndex = confirmationIndex - window.RightBars;
                if (candidateIndex < window.LeftBars)
                {
                    continue;
                }

                var candidate = candles[candidateIndex];
                if (IsSwingHigh(candles, candidateIndex, window))
                {
                    var swing = CreateSwing(
                        candidate,
                        candles[confirmationIndex].CloseTimeUtc,
                        SwingSide.High,
                        degree,
                        candidate.High,
                        previousBySideAndDegree,
                        options.EqualTolerance);
                    swings.Add(swing);
                    if (degree == options.StructureDegree)
                    {
                        latestStructureHigh = swing;
                        consumedHigh = null;
                        latestHighLabel = swing.Label;
                    }
                }

                if (IsSwingLow(candles, candidateIndex, window))
                {
                    var swing = CreateSwing(
                        candidate,
                        candles[confirmationIndex].CloseTimeUtc,
                        SwingSide.Low,
                        degree,
                        candidate.Low,
                        previousBySideAndDegree,
                        options.EqualTolerance);
                    swings.Add(swing);
                    if (degree == options.StructureDegree)
                    {
                        latestStructureLow = swing;
                        consumedLow = null;
                        latestLowLabel = swing.Label;
                    }
                }
            }

            trend = DetermineTrend(latestHighLabel, latestLowLabel);
            if (trend != trendBeforeConfirmation)
            {
                transitions.Add(new StructureStateTransition(
                    trend,
                    candles[confirmationIndex].CloseTimeUtc));
            }

            var trigger = candles[confirmationIndex];
            if (latestStructureHigh is not null && latestStructureHigh != consumedHigh)
            {
                if (IsAboveByMoreThan(trigger.Close, latestStructureHigh.Price, options.BreakTolerance))
                {
                    events.Add(new StructureEvent(
                        ClassifyBreak(trend, StructureDirection.Bullish),
                        StructureDirection.Bullish,
                        latestStructureHigh,
                        trigger));
                    consumedHigh = latestStructureHigh;
                }
                else if (IsAboveByMoreThan(trigger.High, latestStructureHigh.Price, options.BreakTolerance))
                {
                    events.Add(new StructureEvent(
                        StructureEventKind.WickFalseBreakCandidate,
                        StructureDirection.Bullish,
                        latestStructureHigh,
                        trigger));
                }
            }

            if (latestStructureLow is not null && latestStructureLow != consumedLow)
            {
                if (IsBelowByMoreThan(trigger.Close, latestStructureLow.Price, options.BreakTolerance))
                {
                    events.Add(new StructureEvent(
                        ClassifyBreak(trend, StructureDirection.Bearish),
                        StructureDirection.Bearish,
                        latestStructureLow,
                        trigger));
                    consumedLow = latestStructureLow;
                }
                else if (IsBelowByMoreThan(trigger.Low, latestStructureLow.Price, options.BreakTolerance))
                {
                    events.Add(new StructureEvent(
                        StructureEventKind.WickFalseBreakCandidate,
                        StructureDirection.Bearish,
                        latestStructureLow,
                        trigger));
                }
            }
        }

        return new SwingStructureResult(
            options,
            Array.AsReadOnly(swings.ToArray()),
            Array.AsReadOnly(transitions.ToArray()),
            Array.AsReadOnly(events.ToArray()));
    }

    private static SwingPoint CreateSwing(
        Candle source,
        DateTimeOffset confirmedAtUtc,
        SwingSide side,
        SwingDegree degree,
        decimal price,
        IDictionary<(SwingDegree, SwingSide), SwingPoint> previous,
        decimal tolerance)
    {
        var key = (degree, side);
        previous.TryGetValue(key, out var prior);
        var label = ClassifySwing(side, price, prior?.Price, tolerance);
        var swing = new SwingPoint(source, side, degree, price, confirmedAtUtc, label);
        previous[key] = swing;
        return swing;
    }

    private static SwingLabel ClassifySwing(
        SwingSide side,
        decimal price,
        decimal? previousPrice,
        decimal tolerance)
    {
        if (previousPrice is null)
        {
            return SwingLabel.Unclassified;
        }

        if (IsAboveByMoreThan(price, previousPrice.Value, tolerance))
        {
            return side == SwingSide.High ? SwingLabel.HigherHigh : SwingLabel.HigherLow;
        }

        if (IsBelowByMoreThan(price, previousPrice.Value, tolerance))
        {
            return side == SwingSide.High ? SwingLabel.LowerHigh : SwingLabel.LowerLow;
        }

        return side == SwingSide.High ? SwingLabel.EqualHigh : SwingLabel.EqualLow;
    }

    private static StructureTrend DetermineTrend(SwingLabel high, SwingLabel low)
    {
        if (high == SwingLabel.HigherHigh && low == SwingLabel.HigherLow)
        {
            return StructureTrend.Bull;
        }

        if (high == SwingLabel.LowerHigh && low == SwingLabel.LowerLow)
        {
            return StructureTrend.Bear;
        }

        return StructureTrend.Indeterminate;
    }

    private static StructureEventKind ClassifyBreak(
        StructureTrend trend,
        StructureDirection direction) =>
        (trend, direction) switch
        {
            (StructureTrend.Bull, StructureDirection.Bullish) => StructureEventKind.Bos,
            (StructureTrend.Bull, StructureDirection.Bearish) => StructureEventKind.Choch,
            (StructureTrend.Bear, StructureDirection.Bearish) => StructureEventKind.Bos,
            (StructureTrend.Bear, StructureDirection.Bullish) => StructureEventKind.Choch,
            _ => StructureEventKind.UnclassifiedBreak,
        };

    private static bool IsAboveByMoreThan(decimal value, decimal reference, decimal tolerance) =>
        value > reference && value - reference > tolerance;

    private static bool IsBelowByMoreThan(decimal value, decimal reference, decimal tolerance) =>
        value < reference && reference - value > tolerance;

    private static bool IsSwingHigh(
        IReadOnlyList<Candle> candles,
        int candidateIndex,
        SwingWindow window)
    {
        var candidate = candles[candidateIndex].High;
        for (var index = candidateIndex - window.LeftBars;
             index <= candidateIndex + window.RightBars;
             index++)
        {
            if (index != candidateIndex && candidate <= candles[index].High)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsSwingLow(
        IReadOnlyList<Candle> candles,
        int candidateIndex,
        SwingWindow window)
    {
        var candidate = candles[candidateIndex].Low;
        for (var index = candidateIndex - window.LeftBars;
             index <= candidateIndex + window.RightBars;
             index++)
        {
            if (index != candidateIndex && candidate >= candles[index].Low)
            {
                return false;
            }
        }

        return true;
    }
}
