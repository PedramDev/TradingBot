using Research.Application.Metrics;
using Research.Domain.Metrics;

namespace Research.Application.Tests;

public sealed class PerformanceMetricsCalculatorTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Calculate_WhenThereAreNoTrades_ReturnsDefinedEmptyMetrics()
    {
        var metrics = new PerformanceMetricsCalculator().Calculate([], Start, Start.AddDays(1));

        Assert.Equal(0, metrics.TradeCount);
        Assert.Equal(0m, metrics.WinRate);
        Assert.Equal(0m, metrics.ExpectancyR);
        Assert.Null(metrics.ProfitFactor);
        Assert.Null(metrics.RecoveryFactor);
        Assert.Equal(0m, metrics.Exposure);
    }

    [Fact]
    public void Calculate_ForMixedResults_ComputesRMetricsAndDrawdown()
    {
        var outcomes = new[]
        {
            Trade(0, 1, 2m, 3m, 0.5m),
            Trade(2, 3, -1m, 0.5m, 1.2m),
            Trade(4, 5, 0m, 0.2m, 0.1m),
            Trade(6, 7, 1m, 1.5m, 0.3m),
            Trade(8, 9, -2m, 0.4m, 2.2m)
        };

        var metrics = new PerformanceMetricsCalculator().Calculate(outcomes, Start, Start.AddHours(10));

        Assert.Equal(5, metrics.TradeCount);
        Assert.Equal(0.4m, metrics.WinRate);
        Assert.Equal(1.5m, metrics.AverageWinR);
        Assert.Equal(-1.5m, metrics.AverageLossR);
        Assert.Equal(0m, metrics.ExpectancyR);
        Assert.Equal(1m, metrics.ProfitFactor);
        Assert.Equal(2m, metrics.MaximumDrawdownR);
        Assert.Equal(1, metrics.LongestLosingStreak);
        Assert.Equal(0.5m, metrics.Exposure);
        Assert.Equal(1.12m, metrics.AverageMfeR);
        Assert.Equal(0.86m, metrics.AverageMaeR);
        Assert.Equal(TimeSpan.FromHours(1), metrics.AverageTimeInTrade);
        Assert.Equal(0m, metrics.RecoveryFactor);
    }

    [Fact]
    public void Calculate_WhenTradesOverlap_ExposureUsesUnionOfIntervals()
    {
        var outcomes = new[]
        {
            Trade(0, 4, 1m, 1m, 0m),
            Trade(2, 6, 1m, 1m, 0m)
        };

        var metrics = new PerformanceMetricsCalculator().Calculate(outcomes, Start, Start.AddHours(8));

        Assert.Equal(0.75m, metrics.Exposure);
    }

    [Fact]
    public void Calculate_WhenThereAreNoLosses_ProfitFactorAndRecoveryAreUndefined()
    {
        var outcomes = new[] { Trade(0, 1, 1m, 1m, 0m) };

        var metrics = new PerformanceMetricsCalculator().Calculate(outcomes, Start, Start.AddHours(2));

        Assert.Null(metrics.ProfitFactor);
        Assert.Null(metrics.RecoveryFactor);
    }

    [Fact]
    public void Calculate_WhenAllTradesLose_ReportsZeroProfitFactorAndLongestStreak()
    {
        var outcomes = new[]
        {
            Trade(0, 1, -1m, 0m, 1m),
            Trade(1, 2, -2m, 0m, 2m)
        };

        var metrics = new PerformanceMetricsCalculator().Calculate(outcomes, Start, Start.AddHours(2));

        Assert.Equal(0m, metrics.ProfitFactor);
        Assert.Equal(2, metrics.LongestLosingStreak);
        Assert.Equal(-1m, metrics.RecoveryFactor);
    }

    private static TradeOutcome Trade(int entryHour, int exitHour, decimal resultR, decimal mfeR, decimal maeR) =>
        new(Guid.NewGuid(), resultR, mfeR, maeR, Start.AddHours(entryHour), Start.AddHours(exitHour));
}
