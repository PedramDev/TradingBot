namespace TradingBot.Domain;

internal static class Identifier
{
    private const int MaximumLength = 64;

    public static string RequireValid(string value, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(value, parameterName);

        if (value.Length is 0 or > MaximumLength ||
            !string.Equals(value, value.Trim(), StringComparison.Ordinal) ||
            value.Any(character => !IsAllowed(character)))
        {
            throw new ArgumentException(
                "Identifier must be 1-64 uppercase ASCII letters, digits, underscores, hyphens, or periods.",
                parameterName);
        }

        return value;
    }

    private static bool IsAllowed(char value) =>
        value is >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-' or '.';
}
