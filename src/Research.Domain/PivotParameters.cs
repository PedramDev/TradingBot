namespace Research.Domain.Pivots;

public enum TiePolicy
{
    RejectTies = 0
}

public enum OutsideBarPolicy
{
    Reject = 0
}

public sealed record PivotParameters
{
    private static readonly decimal[] SupportedRetracements = [0.30m, 0.35m, 0.38m, 0.40m, 0.50m];

    public PivotParameters(
        int leftWindow,
        int rightWindow,
        decimal minimumRetracement,
        int macdFast,
        int macdSlow,
        int macdSignal,
        TiePolicy tiePolicy = TiePolicy.RejectTies,
        OutsideBarPolicy outsideBarPolicy = OutsideBarPolicy.Reject)
    {
        if (leftWindow is < 2 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(leftWindow));
        }

        if (rightWindow is < 2 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(rightWindow));
        }

        if (!SupportedRetracements.Contains(minimumRetracement))
        {
            throw new ArgumentOutOfRangeException(nameof(minimumRetracement));
        }

        if (macdFast <= 0 || macdSlow <= 0 || macdFast >= macdSlow)
        {
            throw new ArgumentOutOfRangeException(nameof(macdFast), "MACD fast period must be positive and less than slow period.");
        }

        if (macdSignal <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(macdSignal));
        }

        if (tiePolicy != TiePolicy.RejectTies)
        {
            throw new ArgumentOutOfRangeException(nameof(tiePolicy));
        }

        if (outsideBarPolicy != OutsideBarPolicy.Reject)
        {
            throw new ArgumentOutOfRangeException(nameof(outsideBarPolicy));
        }

        LeftWindow = leftWindow;
        RightWindow = rightWindow;
        MinimumRetracement = minimumRetracement;
        MacdFast = macdFast;
        MacdSlow = macdSlow;
        MacdSignal = macdSignal;
        TiePolicy = tiePolicy;
        OutsideBarPolicy = outsideBarPolicy;
    }

    public static PivotParameters Default { get; } = new(3, 3, 0.38m, 12, 26, 9);

    public int LeftWindow { get; }
    public int RightWindow { get; }
    public decimal MinimumRetracement { get; }
    public int MacdFast { get; }
    public int MacdSlow { get; }
    public int MacdSignal { get; }
    public TiePolicy TiePolicy { get; }
    public OutsideBarPolicy OutsideBarPolicy { get; }
}
