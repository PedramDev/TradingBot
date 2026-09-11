namespace TradingBot.Analysis;

public readonly record struct SwingWindow
{
    public SwingWindow(int leftBars, int rightBars)
    {
        if (leftBars <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(leftBars), "Left bars must be positive.");
        }

        if (rightBars <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rightBars), "Right bars must be positive.");
        }

        LeftBars = leftBars;
        RightBars = rightBars;
    }

    public int LeftBars { get; }

    public int RightBars { get; }
}

public sealed record SwingStructureOptions
{
    public SwingStructureOptions(
        SwingWindow? microWindow = null,
        SwingWindow? minorWindow = null,
        SwingWindow? majorWindow = null,
        SwingDegree structureDegree = SwingDegree.Minor,
        decimal equalTolerance = 0m,
        decimal breakTolerance = 0m)
    {
        if (!Enum.IsDefined(structureDegree))
        {
            throw new ArgumentOutOfRangeException(nameof(structureDegree));
        }

        if (equalTolerance < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(equalTolerance));
        }

        if (breakTolerance < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(breakTolerance));
        }

        MicroWindow = microWindow ?? new SwingWindow(2, 2);
        MinorWindow = minorWindow ?? new SwingWindow(5, 5);
        MajorWindow = majorWindow ?? new SwingWindow(10, 10);
        EnsureInitialized(MicroWindow, nameof(microWindow));
        EnsureInitialized(MinorWindow, nameof(minorWindow));
        EnsureInitialized(MajorWindow, nameof(majorWindow));
        StructureDegree = structureDegree;
        EqualTolerance = equalTolerance;
        BreakTolerance = breakTolerance;
    }

    public SwingWindow MicroWindow { get; }

    public SwingWindow MinorWindow { get; }

    public SwingWindow MajorWindow { get; }

    public SwingDegree StructureDegree { get; }

    public decimal EqualTolerance { get; }

    public decimal BreakTolerance { get; }

    internal SwingWindow WindowFor(SwingDegree degree) => degree switch
    {
        SwingDegree.Micro => MicroWindow,
        SwingDegree.Minor => MinorWindow,
        SwingDegree.Major => MajorWindow,
        _ => throw new ArgumentOutOfRangeException(nameof(degree)),
    };

    private static void EnsureInitialized(SwingWindow window, string parameterName)
    {
        if (window.LeftBars <= 0 || window.RightBars <= 0)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                "Swing windows must contain positive left and right bars.");
        }
    }
}
