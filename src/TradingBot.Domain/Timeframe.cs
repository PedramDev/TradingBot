namespace TradingBot.Domain;

public readonly record struct Timeframe
{
    private Timeframe(int minutes)
    {
        Minutes = minutes;
    }

    public static Timeframe M15 { get; } = new(15);

    public static Timeframe H1 { get; } = new(60);

    public static Timeframe H4 { get; } = new(240);

    public int Minutes { get; }

    public TimeSpan Duration => TimeSpan.FromMinutes(Minutes);

    public static Timeframe FromMinutes(int minutes)
    {
        if (minutes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minutes), "Timeframe minutes must be positive.");
        }

        return new Timeframe(minutes);
    }

    public override string ToString() => Minutes switch
    {
        15 => "M15",
        60 => "H1",
        240 => "H4",
        _ => $"M{Minutes}",
    };
}
