using System.Text.Json;
using System.Text.Json.Serialization;
using Research.Application.Configuration;
using Research.Application.Pivots;
using Research.Contracts;
using Research.Domain.Backtesting;
using Research.Domain.Metrics;
using Research.Domain.Runs;

namespace Research.Application.Backtesting;

public sealed class ResearchBacktestEngine(
    IHistoricalCandleSource candleSource,
    IBacktestResultStore resultStore,
    IResearchClock clock,
    ITradeIntentStrategy? tradeIntentStrategy = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<BacktestResult> RunAsync(
        ResearchBacktestRequest request,
        CancellationToken cancellationToken)
        => await ExecuteCoreAsync(request, persistResult: true, persistFailure: true, cancellationToken);

    public async Task<BacktestResult> ExecuteAsync(
        ResearchBacktestRequest request,
        CancellationToken cancellationToken)
        => await ExecuteCoreAsync(request, persistResult: false, persistFailure: false, cancellationToken);

    private async Task<BacktestResult> ExecuteCoreAsync(
        ResearchBacktestRequest request,
        bool persistResult,
        bool persistFailure,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateRequest(request);
        ValidateTradeIntentStrategy(tradeIntentStrategy);

        var startedAt = clock.UtcNow;
        EnsureUtc(startedAt, nameof(clock));
        var strategyCode = tradeIntentStrategy?.StrategyCode ?? JtPivotDetector.StrategyCode;
        var rulesetVersion = tradeIntentStrategy?.RulesetVersion ?? JtPivotDetector.RulesetVersion;
        var parametersJson = SerializeParameters(request.Parameters);
        var executionCostModelJson = SerializeExecutionCostModel(request.CostModel);
        var configuration = ComputeConfigurationIdentity(request, tradeIntentStrategy);

        try
        {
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
            var frames = new SequentialBacktestKernel().Replay(candles, pivots, request.Parameters, cancellationToken);
            var intents = GenerateIntents(request, frames, tradeIntentStrategy, cancellationToken);
            var trades = new DeterministicExecutionKernel().Execute(
                candles, intents, request.CostModel, request.AmbiguityPolicy, cancellationToken);
            IReadOnlyList<TradeOutcome> outcomes = trades.Select(trade => trade.ToOutcome()).ToArray();
            var completedAt = clock.UtcNow;
            EnsureUtc(completedAt, nameof(clock));
            var metricReport = new R4MetricsCalculator().Calculate(
                request.RunId, trades, request.FromUtc, request.ToUtc, completedAt);
            var run = CreateRun(
                request, startedAt, completedAt, BacktestRunStatus.Completed,
                parametersJson, executionCostModelJson, configuration, strategyCode, rulesetVersion, null, null);
            var result = new BacktestResult(run, pivots, frames, outcomes, metricReport.Overall)
            {
                Trades = trades,
                MetricValues = metricReport.Values
            };
            if (persistResult)
            {
                await resultStore.SaveAsync(result, cancellationToken);
            }
            return result;
        }
        catch (OperationCanceledException)
        {
            if (!persistFailure)
            {
                throw;
            }

            var cancelledAt = clock.UtcNow;
            EnsureUtc(cancelledAt, nameof(clock));
            var cancelledRun = CreateRun(
                request, startedAt, cancelledAt, BacktestRunStatus.Cancelled,
                parametersJson, executionCostModelJson, configuration,
                strategyCode, rulesetVersion, "Cancelled", "Research execution was cancelled before completion.");
            try
            {
                await resultStore.SaveTerminalFailureAsync(cancelledRun, CancellationToken.None);
            }
            catch
            {
                // Preserve the cancellation that caused the terminal persistence attempt.
            }
            throw;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            if (!persistFailure)
            {
                throw;
            }

            var failedAt = clock.UtcNow;
            EnsureUtc(failedAt, nameof(clock));
            var failedRun = CreateRun(
                request, startedAt, failedAt, BacktestRunStatus.Failed,
                parametersJson, executionCostModelJson, configuration,
                strategyCode, rulesetVersion, FailureCode(exception), "Research execution failed before completion.");
            try
            {
                await resultStore.SaveTerminalFailureAsync(failedRun, CancellationToken.None);
            }
            catch
            {
                // Preserve the execution exception if terminal persistence also fails.
            }
            throw;
        }
    }

    public static DeterministicConfiguration ComputeConfigurationIdentity(
        ResearchBacktestRequest request,
        ITradeIntentStrategy? strategy)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateRequest(request);
        ValidateTradeIntentStrategy(strategy);
        var strategyCode = strategy?.StrategyCode ?? JtPivotDetector.StrategyCode;
        var rulesetVersion = strategy?.RulesetVersion ?? JtPivotDetector.RulesetVersion;
        var executionCostModelJson = SerializeExecutionCostModel(request.CostModel);
        var parametersJson = SerializeParameters(request.Parameters);
        return DeterministicConfigurationHasher.Compute(JsonSerializer.Serialize(
            new
            {
                EngineVersion = "1",
                request.ExperimentId,
                request.StrategyVersionId,
                request.DatasetDefinitionId,
                StrategyCode = strategyCode,
                RulesetVersion = rulesetVersion,
                DetectorCode = JtPivotDetector.StrategyCode,
                DetectorRulesetVersion = JtPivotDetector.RulesetVersion,
                request.DatasetVersion,
                request.FeatureVersion,
                request.ExecutionModelVersion,
                ExecutionCostModel = JsonSerializer.Deserialize<JsonElement>(executionCostModelJson),
                request.AmbiguityPolicy,
                request.Symbol,
                request.Timeframe,
                request.FromUtc,
                request.ToUtc,
                Parameters = JsonSerializer.Deserialize<JsonElement>(parametersJson),
                request.RandomSeed
            },
            JsonOptions));
    }

    private static void ValidateTradeIntentStrategy(ITradeIntentStrategy? strategy)
    {
        if (strategy is not null &&
            (string.IsNullOrWhiteSpace(strategy.StrategyCode) ||
             strategy.RulesetVersion <= 0 ||
             StringComparer.Ordinal.Equals(strategy.StrategyCode, JtPivotDetector.StrategyCode)))
        {
            throw new ArgumentException(
                "A trade intent strategy requires its own valid, non-detector strategy identity.",
                nameof(strategy));
        }
    }

    private static BacktestRun CreateRun(
        ResearchBacktestRequest request,
        DateTimeOffset startedAt,
        DateTimeOffset completedAt,
        BacktestRunStatus status,
        string parametersJson,
        string executionCostModelJson,
        DeterministicConfiguration configuration,
        string strategyCode,
        int rulesetVersion,
        string? failureCode,
        string? failureDetail) => new(
            request.RunId,
            strategyCode,
            rulesetVersion,
            request.DatasetVersion,
            request.FeatureVersion,
            parametersJson,
            request.Symbol,
            request.Timeframe,
            request.FromUtc,
            request.ToUtc,
            startedAt,
            completedAt,
            status,
            request.RandomSeed)
        {
            ExperimentId = request.ExperimentId,
            StrategyVersionId = request.StrategyVersionId,
            DatasetDefinitionId = request.DatasetDefinitionId,
            IdempotencyKey = request.IdempotencyKey,
            CanonicalConfigurationJson = configuration.CanonicalJson,
            ConfigurationHash = configuration.Hash,
            ConfigurationHashAlgorithm = configuration.HashAlgorithm,
            FailureCode = failureCode,
            FailureDetail = failureDetail,
            ExecutionModelVersion = request.ExecutionModelVersion,
            ExecutionCostModelJson = executionCostModelJson,
            AmbiguityPolicy = request.AmbiguityPolicy
        };

    private static string FailureCode(Exception exception) => exception switch
    {
        InvalidDataException => "InvalidData",
        ArgumentException => "InvalidInput",
        _ => "ExecutionFailure"
    };

    private static IReadOnlyList<Research.Domain.Backtesting.TradeIntent> GenerateIntents(
        ResearchBacktestRequest request,
        IReadOnlyList<BacktestFrame> frames,
        ITradeIntentStrategy? strategy,
        CancellationToken cancellationToken)
    {
        if (strategy is null)
        {
            return [];
        }

        var intents = new List<Research.Domain.Backtesting.TradeIntent>();
        foreach (var frame in frames)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var frameIntents = strategy.Evaluate(request, frame, cancellationToken)
                ?? throw new InvalidDataException("The trade intent strategy returned a null collection.");
            foreach (var intent in frameIntents)
            {
                if (intent.RunId != request.RunId ||
                    intent.SignalSequence != frame.Candle.Sequence ||
                    intent.SignalTimeUtc != frame.Candle.CloseTimeUtc)
                {
                    throw new InvalidDataException(
                        "Trade intents must belong to the run and the current confirmation-safe frame.");
                }

                intents.Add(intent);
            }
        }

        return intents;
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

    private static string SerializeExecutionCostModel(Research.Domain.Backtesting.ExecutionCostModel costModel) =>
        JsonSerializer.Serialize(
            new
            {
                costModel.SpreadPerUnit,
                costModel.SlippagePerUnitPerSide,
                costModel.CommissionPerUnitPerSide,
                costModel.SwapPerUnitPerBar
            },
            JsonOptions);

    private static void ValidateRequest(ResearchBacktestRequest request)
    {
        ArgumentNullException.ThrowIfNull(request.CostModel);
        if (!Enum.IsDefined(request.AmbiguityPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(request));
        }

        if (request.RunId == Guid.Empty ||
            request.ExperimentId == Guid.Empty ||
            request.StrategyVersionId == Guid.Empty ||
            request.DatasetDefinitionId == Guid.Empty)
        {
            throw new ArgumentException("Run and foundation identifiers are required.", nameof(request));
        }

        if (string.IsNullOrWhiteSpace(request.IdempotencyKey) ||
            string.IsNullOrWhiteSpace(request.Symbol) ||
            string.IsNullOrWhiteSpace(request.Timeframe) ||
            string.IsNullOrWhiteSpace(request.DatasetVersion) ||
            string.IsNullOrWhiteSpace(request.FeatureVersion) ||
            string.IsNullOrWhiteSpace(request.ExecutionModelVersion))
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
        Research.Domain.MarketData.ResearchCandle? previous = null;
        foreach (var candle in candles)
        {
            if (!StringComparer.Ordinal.Equals(candle.Symbol, request.Symbol) ||
                !StringComparer.Ordinal.Equals(candle.Timeframe, request.Timeframe) ||
                !StringComparer.Ordinal.Equals(candle.DatasetVersion, request.DatasetVersion) ||
                candle.OpenTimeUtc.Offset != TimeSpan.Zero ||
                candle.CloseTimeUtc.Offset != TimeSpan.Zero ||
                candle.CloseTimeUtc < request.FromUtc ||
                candle.CloseTimeUtc > request.ToUtc)
            {
                throw new InvalidDataException("The candle source returned data outside the requested identity or UTC range.");
            }

            if (candle.CloseTimeUtc <= candle.OpenTimeUtc ||
                (previous is not null && (candle.Sequence <= previous.Sequence || candle.CloseTimeUtc <= previous.CloseTimeUtc)))
            {
                throw new InvalidDataException("The candle source returned candles that are not strictly ordered.");
            }

            previous = candle;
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
