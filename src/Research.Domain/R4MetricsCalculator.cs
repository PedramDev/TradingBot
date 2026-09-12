using System.Security.Cryptography;
using System.Text;
using Research.Domain.Foundation;

namespace Research.Domain.Metrics;

public static class PerformanceMetricDefinitions
{
    public const string Version = "r4-v1";
    public const int Count = 16;

    internal static readonly (string Name, string Unit, Func<PerformanceMetrics, decimal?> Select)[] All =
    [
        ("TradeCount", "count", metrics => metrics.TradeCount),
        ("GrossPnL", "pnl", metrics => metrics.GrossPnl),
        ("NetPnL", "pnl", metrics => metrics.NetPnl),
        ("WinRate", "ratio", metrics => metrics.WinRate),
        ("PayoffRatio", "ratio", metrics => metrics.PayoffRatio),
        ("ProfitFactor", "ratio", metrics => metrics.ProfitFactor),
        ("Expectancy", "R", metrics => metrics.ExpectancyR),
        ("MaxDrawdown", "pnl", metrics => metrics.MaximumDrawdownPnl),
        ("AverageR", "R", metrics => metrics.AverageR),
        ("MedianR", "R", metrics => metrics.MedianR),
        ("MAE", "R", metrics => metrics.AverageMaeR),
        ("MFE", "R", metrics => metrics.AverageMfeR),
        ("SpreadCost", "pnl", metrics => metrics.SpreadCost),
        ("CommissionCost", "pnl", metrics => metrics.CommissionCost),
        ("SlippageCost", "pnl", metrics => metrics.SlippageCost),
        ("SwapCost", "pnl", metrics => metrics.SwapCost)
    ];
}

public sealed record R4MetricReport(
    PerformanceMetrics Overall,
    IReadOnlyList<BacktestMetric> Values);

public sealed class R4MetricsCalculator
{
    public const string UnknownDimension = "Unknown";

    public R4MetricReport Calculate(
        Guid runId,
        IReadOnlyList<BacktestTrade> trades,
        DateTimeOffset observationStartUtc,
        DateTimeOffset observationEndUtc,
        DateTimeOffset calculatedAtUtc)
    {
        if (runId == Guid.Empty)
        {
            throw new ArgumentException("Run identifier is required.", nameof(runId));
        }

        ArgumentNullException.ThrowIfNull(trades);
        if (calculatedAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Calculation timestamp must use UTC offset.", nameof(calculatedAtUtc));
        }

        if (trades.Any(trade => trade.RunId != runId) ||
            trades.Select(trade => trade.TradeId).Distinct().Count() != trades.Count)
        {
            throw new ArgumentException("Trades must have unique identifiers and belong to the requested run.", nameof(trades));
        }

        var calculator = new PerformanceMetricsCalculator();
        var overall = calculator.CalculateTrades(trades, observationStartUtc, observationEndUtc);
        var groups = BuildGroups(trades);
        var values = new List<BacktestMetric>(groups.Count * PerformanceMetricDefinitions.Count);

        foreach (var group in groups)
        {
            var metrics = group.Scope == MetricScope.Overall
                ? overall
                : calculator.CalculateTrades(group.Trades, observationStartUtc, observationEndUtc);
            foreach (var definition in PerformanceMetricDefinitions.All)
            {
                values.Add(new BacktestMetric(
                    CreateMetricId(runId, definition.Name, group),
                    runId,
                    PerformanceMetricDefinitions.Version,
                    definition.Name,
                    definition.Select(metrics),
                    definition.Unit,
                    group.Scope,
                    group.Symbol,
                    group.Timeframe,
                    group.Session,
                    group.Regime,
                    group.CalendarYear,
                    calculatedAtUtc));
            }
        }

        return new R4MetricReport(overall, values);
    }

    private static List<MetricGroup> BuildGroups(IReadOnlyList<BacktestTrade> trades)
    {
        var groups = new List<MetricGroup>
        {
            new(MetricScope.Overall, null, null, null, null, null, trades)
        };
        groups.AddRange(trades.GroupBy(trade => trade.Symbol, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new MetricGroup(MetricScope.Symbol, group.Key, null, null, null, null, group.ToArray())));
        groups.AddRange(trades.GroupBy(trade => trade.Timeframe, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new MetricGroup(MetricScope.Timeframe, null, group.Key, null, null, null, group.ToArray())));
        groups.AddRange(trades.GroupBy(trade => Dimension(trade.Session), StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new MetricGroup(MetricScope.Session, null, null, group.Key, null, null, group.ToArray())));
        groups.AddRange(trades.GroupBy(trade => Dimension(trade.Regime), StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new MetricGroup(MetricScope.Regime, null, null, null, group.Key, null, group.ToArray())));
        groups.AddRange(trades.GroupBy(trade => trade.ExitTimeUtc.Year)
            .OrderBy(group => group.Key)
            .Select(group => new MetricGroup(MetricScope.CalendarYear, null, null, null, null, group.Key, group.ToArray())));
        return groups;
    }

    private static string Dimension(string? value) =>
        string.IsNullOrWhiteSpace(value) ? UnknownDimension : value;

    private static Guid CreateMetricId(Guid runId, string metricName, MetricGroup group)
    {
        var identity = string.Join(
            "|",
            runId.ToString("N"),
            PerformanceMetricDefinitions.Version,
            metricName,
            group.Scope,
            group.Symbol ?? string.Empty,
            group.Timeframe ?? string.Empty,
            group.Session ?? string.Empty,
            group.Regime ?? string.Empty,
            group.CalendarYear?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(identity));
        return new Guid(hash.AsSpan(0, 16), bigEndian: true);
    }

    private sealed record MetricGroup(
        MetricScope Scope,
        string? Symbol,
        string? Timeframe,
        string? Session,
        string? Regime,
        int? CalendarYear,
        IReadOnlyList<BacktestTrade> Trades);
}
