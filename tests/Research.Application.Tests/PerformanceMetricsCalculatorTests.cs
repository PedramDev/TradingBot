using Research.Domain.Metrics;
using Research.Domain.Foundation;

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

    [Fact]
    public void CalculateTrades_ComputesR4PnlRAndCostMetricsFromAuditableTrades()
    {
        var runId = Guid.NewGuid();
        var trades = new[]
        {
            Trade(runId, 0, 2, 120m, 100m, 2m, 5m, 10m, 3m, 5m, 10m, 2m),
            Trade(runId, 3, 5, -40m, -50m, -1m, 1m, 10m, 1m, 9m, 0m, 0m),
            Trade(runId, 6, 8, 30m, 20m, 1m, 4m, 10m, 0m, 10m, 0m, 0m)
        };

        var metrics = new PerformanceMetricsCalculator().CalculateTrades(trades, Start, Start.AddHours(12));

        Assert.Equal(3, metrics.TradeCount);
        Assert.Equal(110m, metrics.GrossPnl);
        Assert.Equal(70m, metrics.NetPnl);
        Assert.Equal(0.666666666667m, metrics.WinRate);
        Assert.Equal(1.5m, metrics.PayoffRatio);
        Assert.Equal(2.4m, metrics.ProfitFactor);
        Assert.Equal(0.666666666667m, metrics.ExpectancyR);
        Assert.Equal(50m, metrics.MaximumDrawdownPnl);
        Assert.Equal(0.666666666667m, metrics.AverageR);
        Assert.Equal(1m, metrics.MedianR);
        Assert.Equal(3.333333333333m, metrics.AverageMfeR);
        Assert.Equal(10m, metrics.AverageMaeR);
        Assert.Equal(4m, metrics.SpreadCost);
        Assert.Equal(24m, metrics.CommissionCost);
        Assert.Equal(10m, metrics.SlippageCost);
        Assert.Equal(2m, metrics.SwapCost);
    }

    [Fact]
    public void ProjectR4Metrics_ProducesDeterministicIndependentBreakdownsAndUndefinedRatios()
    {
        var runId = Guid.NewGuid();
        var calculatedAt = Start.AddDays(2);
        var first = Trade(runId, 0, 2, 120m, 100m, 2m, 5m, 1m, 3m, 5m, 10m, 2m);
        var second = Trade(runId, 3, 5, 30m, 20m, 1m, 4m, 1m, 0m, 10m, 0m, 0m) with
        {
            Symbol = "ETHUSDT",
            Timeframe = "H1",
            Session = null,
            Regime = null,
            ExitTimeUtc = new DateTimeOffset(2027, 1, 1, 1, 0, 0, TimeSpan.Zero),
            EntryTimeUtc = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero)
        };
        var observationEnd = new DateTimeOffset(2027, 1, 2, 0, 0, 0, TimeSpan.Zero);
        var calculator = new R4MetricsCalculator();

        var report = calculator.Calculate(runId, [second, first], Start, observationEnd, calculatedAt);
        var repeated = calculator.Calculate(runId, [first, second], Start, observationEnd, calculatedAt);

        Assert.Equal(PerformanceMetricDefinitions.Count * 11, report.Values.Count);
        Assert.Equal(report.Values, repeated.Values);
        Assert.Equal(
            [MetricScope.Overall, MetricScope.Symbol, MetricScope.Timeframe, MetricScope.Session, MetricScope.Regime, MetricScope.CalendarYear],
            report.Values.Select(metric => metric.Scope).Distinct());
        Assert.Contains(report.Values, metric => metric.Scope == MetricScope.Session && metric.Session == "Unknown");
        Assert.Contains(report.Values, metric => metric.Scope == MetricScope.Regime && metric.Regime == "Unknown");
        Assert.Contains(report.Values, metric =>
            metric.Scope == MetricScope.CalendarYear && metric.CalendarYear == 2027 && metric.Name == "NetPnL" && metric.Value == 20m);
        Assert.Contains(report.Values, metric =>
            metric.Scope == MetricScope.Symbol && metric.Symbol == "ETHUSDT" && metric.Name == "ProfitFactor" && metric.Value is null);
    }

    [Fact]
    public void CalculateTrades_WhenNetPnlAndRSignsDisagree_RejectsInconsistentEvidence()
    {
        var runId = Guid.NewGuid();
        var trade = Trade(runId, 0, 2, 120m, 100m, 2m, 5m, 1m, 3m, 5m, 10m, 2m) with
        {
            ResultR = -2m
        };

        Assert.Throws<ArgumentException>(() =>
            new PerformanceMetricsCalculator().CalculateTrades([trade], Start, Start.AddHours(3)));
    }

    [Fact]
    public void CalculateTrades_WhenInitMutationMakesACostNegative_RejectsInconsistentEvidence()
    {
        var runId = Guid.NewGuid();
        var trade = Trade(runId, 0, 2, 120m, 100m, 2m, 5m, 1m, 3m, 5m, 10m, 2m) with
        {
            SpreadCost = -1m,
            CommissionCost = 9m
        };

        Assert.Throws<ArgumentException>(() =>
            new PerformanceMetricsCalculator().CalculateTrades([trade], Start, Start.AddHours(3)));
    }

    [Fact]
    public void CalculateTrades_WhenEveryTradeWins_LeavesLossDependentRatiosUndefined()
    {
        var runId = Guid.NewGuid();
        var metrics = new PerformanceMetricsCalculator().CalculateTrades(
            [Trade(runId, 0, 2, 110m, 100m, 2m, 3m, 1m, 1m, 9m, 0m, 0m)],
            Start,
            Start.AddHours(3));

        Assert.Null(metrics.PayoffRatio);
        Assert.Null(metrics.ProfitFactor);
    }

    [Fact]
    public void CalculateTrades_WhenEveryTradeLoses_ReportsZeroLossDependentRatios()
    {
        var runId = Guid.NewGuid();
        var metrics = new PerformanceMetricsCalculator().CalculateTrades(
            [Trade(runId, 0, 2, -90m, -100m, -2m, 1m, 3m, 1m, 9m, 0m, 0m)],
            Start,
            Start.AddHours(3));

        Assert.Equal(0m, metrics.PayoffRatio);
        Assert.Equal(0m, metrics.ProfitFactor);
    }

    [Fact]
    public void CalculateTrades_WhenExitTimesTie_UsesTradeIdAsStableDrawdownOrder()
    {
        var runId = Guid.NewGuid();
        var winner = Trade(runId, 0, 2, 110m, 100m, 2m, 3m, 1m, 1m, 9m, 0m, 0m) with
        {
            TradeId = Guid.Parse("00000000-0000-0000-0000-000000000001")
        };
        var loser = Trade(runId, 0, 2, -40m, -50m, -1m, 1m, 2m, 1m, 9m, 0m, 0m) with
        {
            TradeId = Guid.Parse("00000000-0000-0000-0000-000000000002")
        };
        var calculator = new PerformanceMetricsCalculator();

        var forward = calculator.CalculateTrades([winner, loser], Start, Start.AddHours(3));
        var reversed = calculator.CalculateTrades([loser, winner], Start, Start.AddHours(3));

        Assert.Equal(50m, forward.MaximumDrawdownPnl);
        Assert.Equal(forward, reversed);
    }

    [Fact]
    public void CalculateTrades_WhenSeveralExitTimesTie_IsIndependentOfInputPermutation()
    {
        var runId = Guid.NewGuid();
        var firstLoss = Trade(runId, 0, 2, -40m, -40m, -4m, 1m, 4m, 0m, 0m, 0m, 0m) with
        {
            TradeId = Guid.Parse("00000000-0000-0000-0000-000000000001")
        };
        var winner = Trade(runId, 0, 2, 30m, 30m, 3m, 3m, 1m, 0m, 0m, 0m, 0m) with
        {
            TradeId = Guid.Parse("00000000-0000-0000-0000-000000000002")
        };
        var secondLoss = firstLoss with
        {
            TradeId = Guid.Parse("00000000-0000-0000-0000-000000000003")
        };
        var calculator = new PerformanceMetricsCalculator();

        var first = calculator.CalculateTrades([winner, firstLoss, secondLoss], Start, Start.AddHours(3));
        var second = calculator.CalculateTrades([firstLoss, winner, secondLoss], Start, Start.AddHours(3));

        Assert.Equal(first, second);
    }

    private static TradeOutcome Trade(int entryHour, int exitHour, decimal resultR, decimal mfeR, decimal maeR) =>
        new(Guid.NewGuid(), resultR, mfeR, maeR, Start.AddHours(entryHour), Start.AddHours(exitHour));

    private static BacktestTrade Trade(
        Guid runId,
        int entryHour,
        int exitHour,
        decimal grossPnl,
        decimal netPnl,
        decimal resultR,
        decimal mfeR,
        decimal maeR,
        decimal spreadCost,
        decimal commissionCost,
        decimal slippageCost,
        decimal swapCost) =>
        new(
            Guid.NewGuid(), runId, "BTCUSDT", "M15", TradeDirection.Long,
            Start.AddHours(entryHour), Start.AddHours(exitHour), 100m, 101m, 1m,
            grossPnl, netPnl, spreadCost, commissionCost, slippageCost, swapCost,
            resultR, mfeR, maeR, 99m, 102m, "London", "Trend");
}
