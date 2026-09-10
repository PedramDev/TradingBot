using System.Text.Json;
using System.Text.Json.Serialization;
using Research.Application.Pivots;
using Research.Contracts;
using Research.Domain.Metrics;
using Research.Domain.Runs;

namespace Research.Application.Backtesting;

public sealed class ResearchBacktestEngine(
    IHistoricalCandleSource candleSource,
    IBacktestResultStore resultStore,
    IResearchClock clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<BacktestResult> RunAsync(
        ResearchBacktestRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateRequest(request);

        var startedAt = clock.UtcNow;
        EnsureUtc(startedAt, nameof(clock));
        var candles = await candleSource.LoadAsync(
            new CandleRangeRequest(
                request.Symbol,
                request.Timeframe,
                request.FromUtc,
                request.ToUtc,
                request.DatasetVersion),
            cancellationToken);

        ValidateLoadedCandles(candles, request);
        cancellationToken.ThrowIfCancellationRequested();
        var pivots = new JtPivotDetector().Detect(candles, request.Parameters, cancellationToken);
        var frames = new SequentialBacktestKernel().Replay(candles, pivots, cancellationToken);
        IReadOnlyList<TradeOutcome> outcomes = [];
        var metrics = new PerformanceMetricsCalculator().Calculate(outcomes, request.FromUtc, request.ToUtc);
        var completedAt = clock.UtcNow;
        EnsureUtc(completedAt, nameof(clock));
        var run = new BacktestRun(
            request.RunId,
            JtPivotDetector.StrategyCode,
            JtPivotDetector.RulesetVersion,
            request.DatasetVersion,
            request.FeatureVersion,
            SerializeParameters(request.Parameters),
            request.Symbol,
            request.Timeframe,
            request.FromUtc,
            request.ToUtc,
            startedAt,
            completedAt,
            BacktestRunStatus.Completed,
            request.RandomSeed);
        var result = new BacktestResult(run, pivots, frames, outcomes, metrics);
        await resultStore.SaveAsync(result, cancellationToken);
        return result;
    }

    private static string SerializeParameters(Research.Domain.Pivots.PivotParameters parameters) =>
        JsonSerializer.Serialize(
            new
            {
                parameters.LeftWindow,
                parameters.RightWindow,
                parameters.MinimumRetracement,
                parameters.MacdFast,
                parameters.MacdSlow,
                parameters.MacdSignal,
                parameters.TiePolicy,
                parameters.OutsideBarPolicy
            },
            JsonOptions);

    private static void ValidateRequest(ResearchBacktestRequest request)
    {
        if (request.RunId == Guid.Empty)
        {
            throw new ArgumentException("Run ID is required.", nameof(request));
        }

        if (string.IsNullOrWhiteSpace(request.Symbol) ||
            string.IsNullOrWhiteSpace(request.Timeframe) ||
            string.IsNullOrWhiteSpace(request.DatasetVersion) ||
            string.IsNullOrWhiteSpace(request.FeatureVersion))
        {
            throw new ArgumentException("Symbol, timeframe, dataset version, and feature version are required.", nameof(request));
        }

        EnsureUtc(request.FromUtc, nameof(request));
        EnsureUtc(request.ToUtc, nameof(request));
        if (request.ToUtc <= request.FromUtc)
        {
            throw new ArgumentOutOfRangeException(nameof(request));
        }
    }

    private static void ValidateLoadedCandles(
        IReadOnlyList<Research.Domain.MarketData.ResearchCandle> candles,
        ResearchBacktestRequest request)
    {
        foreach (var candle in candles)
        {
            if (!StringComparer.Ordinal.Equals(candle.Symbol, request.Symbol) ||
                !StringComparer.Ordinal.Equals(candle.Timeframe, request.Timeframe) ||
                candle.CloseTimeUtc < request.FromUtc ||
                candle.CloseTimeUtc > request.ToUtc)
            {
                throw new InvalidDataException("The candle source returned data outside the requested identity or UTC range.");
            }
        }
    }

    private static void EnsureUtc(DateTimeOffset timestamp, string parameterName)
    {
        if (timestamp.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must have a UTC offset.", parameterName);
        }
    }
}
