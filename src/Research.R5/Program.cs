using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Research.Application.Backtesting;
using Research.Application.Configuration;
using Research.Application.Experiments;

using Research.Application.Pivots;
using Research.Contracts;
using Research.Domain.Backtesting;
using Research.Domain.Foundation;
using Research.Domain.MarketData;
using Research.Domain.Runs;
using Research.Infrastructure.Persistence;
using Research.Infrastructure.Repositories;
using Research.R5;

const string DatasetVersion = "binance-spot-xautusdt-15m-20260601-20260901-v1";
const string DatasetHash = "74926f08e8ccdc906c1d23ce5c53c86cea2a99b66468b3b1f4482e5faf1da0bc";
const string DatasetName = "Binance Spot XAUTUSDT 15m 2026-06-01/2026-09-01";
const string DatasetSourceHash = "237b6c2ddd0fd0b949e6f35039896fdc8a4ecbf37c4ce2788bab7f434004b226";
const int ExpectedCandleCount = 8832;
var datasetId = Guid.Parse("de0166dd-a807-5ac6-bb96-836c156ced3e");
var datasetSourceId = Guid.Parse("c2f6cff3-34af-5748-a30e-f269ddfda96c");
var approvalSourceId = Guid.Parse("036c356f-c2f4-41c3-a0e2-93bf1e3c86a8");
var claimId = Guid.Parse("bcbe3aa5-94e0-473f-a018-7c81e9bf580c");
var strategyDefinitionId = Guid.Parse("c2923c4d-ab11-46cd-8b22-aaeb60ceae33");
var strategyVersionId = Guid.Parse("cb0ed8a0-63de-462d-a94c-d84878ed7e72");
var experimentId = Guid.Parse("65acd0fb-d000-4d5b-b2d5-3133e49f1ee4");
var runId = Guid.Parse("bd8d21b6-c9c5-4b28-88b7-26dc9bd05de9");
var validationResultId = Guid.Parse("a3ee9df8-c423-416b-b42d-07cbc6deb17f");
var approvalTimeUtc = new DateTimeOffset(2026, 9, 14, 17, 32, 59, 850, TimeSpan.Zero);
var specification = R5DetectorExperimentSpecification.Approved;
var jsonOptions = new JsonSerializerOptions
{
    WriteIndented = true,
    Converters = { new JsonStringEnumConverter() }
};

try
{
    var options = ResearchDbContextConfiguration.ConfigureTradingBotDatabase(
        new DbContextOptionsBuilder<ResearchDbContext>()).Options;
    await using var dbContext = new ResearchDbContext(options);
    if ((await dbContext.Database.GetPendingMigrationsAsync()).Any())
    {
        throw new InvalidOperationException("Research schema has pending migrations. The experiment was not started.");
    }

    var outputDirectory = RequiredArgument(args, "--output");
    var repositoryState = GitRepositoryStateReader.ReadSourceCheckout(
    AppContext.BaseDirectory,
    Path.Combine("src", "Research.R5", "Research.R5.csproj"));
    var commitSha = repositoryState.CommitSha;

    var datasetEntity = await dbContext.DatasetDefinitions.AsNoTracking()
        .SingleOrDefaultAsync(item => item.DatasetDefinitionId == datasetId)
        ?? throw new InvalidOperationException("The approved dataset definition does not exist. The experiment was not started.");
    var dataset = new DatasetDefinition(
        datasetEntity.DatasetDefinitionId,
        datasetEntity.SourceId,
        datasetEntity.Name,
        datasetEntity.Version,
        datasetEntity.Symbol,
        datasetEntity.Timeframe,
        datasetEntity.FromUtc,
        datasetEntity.ToUtc,
        datasetEntity.CandleCount,
        datasetEntity.CanonicalManifestJson,
        datasetEntity.HashAlgorithm,
        datasetEntity.ContentHash,
        datasetEntity.CreatedAtUtc);
    var datasetSourceEntity = await dbContext.ResearchSources.AsNoTracking()
        .SingleOrDefaultAsync(item => item.SourceId == datasetSourceId)
        ?? throw new InvalidOperationException("The approved dataset provenance source does not exist. The experiment was not started.");
    var datasetSource = new ResearchSource(
        datasetSourceEntity.SourceId,
        datasetSourceEntity.Name,
        datasetSourceEntity.SourceType,
        datasetSourceEntity.Reference,
        datasetSourceEntity.Revision,
        datasetSourceEntity.HashAlgorithm,
        datasetSourceEntity.ContentHash,
        datasetSourceEntity.RetrievedAtUtc);

    var candleSource = new EfHistoricalCandleSource(dbContext);
    var candles = await candleSource.LoadAsync(
        new CandleRangeRequest("XAUTUSDT", "M15", specification.TrainingFromUtc, specification.ValidationToUtc, DatasetVersion),
        CancellationToken.None);
    var datasetIntegrity = R5DatasetIntegrityValidator.Validate(
        dataset,
        datasetSource,
        candles,
        new R5DatasetExpectedIdentity(
            datasetId,
            datasetSourceId,
            DatasetName,
            DatasetVersion,
            "XAUTUSDT",
            "M15",
            specification.TrainingFromUtc,
            specification.ValidationToUtc,
            ExpectedCandleCount,
            "SHA-256",
            DatasetHash,
            "Binance Public Data Archive / data.binance.vision",
            "MarketDataArchive",
            "https://data.binance.vision/",
            "Spot monthly klines; timestamps in microseconds for 2025 onward",
            "SHA-256",
            DatasetSourceHash,
            TimeSpan.FromMinutes(15)));
    if (!datasetIntegrity.Passed)
    {
        throw new InvalidDataException(
            $"Approved dataset integrity verification failed: {string.Join(", ", datasetIntegrity.Failures)}. The experiment was not started.");
    }

    var strategyDefinitionConfiguration = DeterministicConfigurationHasher.Compute(JsonSerializer.Serialize(new
    {
        specification.Version,
        specification.Mode,
        specification.StrategyCode,
        specification.RulesetVersion,
        specification.FeatureVersion,
        Parameters = specification.Parameters,
        EmitsTradeIntents = false,
        EntryRules = "NONE",
        StopRules = "NONE",
        TargetRules = "NONE",
        Quantity = "NONE",
        PositionConcurrency = "NONE",
        ProfitabilityInference = "FORBIDDEN"
    }, jsonOptions));
    var experimentParameters = DeterministicConfigurationHasher.Compute(JsonSerializer.Serialize(new
    {
        specification.Version,
        specification.Mode,
        specification.ClaimStatement,
        specification.NullHypothesis,
        DatasetDefinitionId = datasetId,
        DatasetVersion,
        DatasetHash,
        specification.FeatureVersion,
        specification.ExecutionModelVersion,
        CostModel = ExecutionCostModel.Zero,
        AmbiguityPolicy = IntrabarAmbiguityPolicy.StopFirst,
        FullFillAssumption = false,
        PartialFills = "NOT_APPLICABLE_NO_ORDERS",
        Latency = "NOT_APPLICABLE_NO_ORDERS",
        EndOfDataBehavior = "NOT_APPLICABLE_NO_POSITIONS",
        specification.ParameterSearchSpace,
        specification.Comparator,
        specification.RandomSeed,
        specification.TrainingFromUtc,
        specification.TrainingToUtc,
        specification.ValidationFromUtc,
        specification.ValidationToUtc,
        WarmupPolicy = "LOAD_FULL_DATASET_BEFORE_SPLIT; CLASSIFY_BY_CONFIRMATION_TIME_UTC",
        PrimaryMetric = "VALIDATION_CONFIRMED_PIVOT_COUNT",
        specification.MinimumSupportingEventCount,
        Passed = "ALL_INTEGRITY_GATES_PASS_AND_VALIDATION_CONFIRMED_PIVOT_COUNT_GTE_1",
        Failed = "ALL_INTEGRITY_GATES_PASS_AND_VALIDATION_CONFIRMED_PIVOT_COUNT_EQ_0",
        Inconclusive = "ANY_INTEGRITY_GATE_FAILS_OR_EXECUTION_DOES_NOT_COMPLETE",
        specification.ProfitabilityDisclaimer
    }, jsonOptions));
    var approvalIdentity = DeterministicConfigurationHasher.Compute(JsonSerializer.Serialize(new
    {
        Approval = specification,
        StrategyDefinitionHash = strategyDefinitionConfiguration.Hash,
        ExperimentParametersHash = experimentParameters.Hash,
        DatasetDefinitionId = datasetId
    }, jsonOptions));

    var source = new ResearchSource(
        approvalSourceId,
        "Owner-approved R5 JT-PIVOT-001 detector-only experiment specification",
        "OwnerApproval",
        "owner-approval:R5.EXPERIMENT.V1",
        specification.Version,
        "SHA-256",
        approvalIdentity.Hash,
        approvalTimeUtc);
    var claim = new ResearchClaim(
        claimId,
        source.SourceId,
        specification.ClaimStatement,
        specification.InitialClaimStatus,
        approvalTimeUtc);
    var strategyDefinition = new StrategyDefinition(
        strategyDefinitionId,
        specification.StrategyCode,
        "Research-only JT-PIVOT-001/v1 feature detector. Emits no trade intents and supports no profitability inference.",
        approvalTimeUtc);
    var strategyVersion = new StrategyVersion(
        strategyVersionId,
        strategyDefinition.StrategyDefinitionId,
        specification.RulesetVersion,
        strategyDefinitionConfiguration.CanonicalJson,
        strategyDefinitionConfiguration.Hash,
        approvalTimeUtc);
    var experiment = new Experiment(
        experimentId,
        claim.ClaimId,
        strategyVersion.StrategyVersionId,
        dataset.DatasetDefinitionId,
        "R5 first real-data JT-PIVOT-001 detector-presence validation",
        "Determine whether causally confirmed JT-PIVOT-001/v1 evidence exists in the untouched August 2026 holdout without making trading or profitability claims.",
        experimentParameters.CanonicalJson,
        approvalTimeUtc);
    var catalog = new EfResearchCatalogRepository(dbContext);
    await catalog.AttachExperimentToAcceptedDatasetAsync(
        new ResearchFoundationBundle(source, claim, strategyDefinition, strategyVersion, dataset, experiment),
        CancellationToken.None);

    var provisionalRequest = new ResearchBacktestRequest(
        runId,
        "pending",
        experimentId,
        strategyVersionId,
        datasetId,
        "XAUTUSDT",
        "M15",
        specification.TrainingFromUtc,
        specification.ValidationToUtc,
        DatasetVersion,
        specification.FeatureVersion,
        specification.Parameters,
        specification.RandomSeed)
    {
        ExecutionModelVersion = specification.ExecutionModelVersion,
        CostModel = ExecutionCostModel.Zero,
        AmbiguityPolicy = IntrabarAmbiguityPolicy.StopFirst
    };
    var configurationIdentity = ResearchBacktestEngine.ComputeConfigurationIdentity(provisionalRequest, null);
    var idempotencyIdentity = DeterministicConfigurationHasher.Compute(JsonSerializer.Serialize(new
    {
        specification.Version,
        ExperimentId = experimentId,
        DatasetDefinitionId = datasetId,
        Detector = $"{specification.StrategyCode}/v{specification.RulesetVersion}",
        ConfigurationHash = configurationIdentity.Hash
    }, jsonOptions));
    var request = provisionalRequest with { IdempotencyKey = $"r5-v1:{idempotencyIdentity.Hash}" };

    var resultStore = new EfBacktestResultStore(dbContext);
    var engine = new ResearchBacktestEngine(
        new InMemoryCandleSource(candles),
        resultStore,
        new SystemResearchClock());
    var result = await engine.ExecuteAsync(request, CancellationToken.None);
    var configurationIdentityPassed =
        result.Run.ConfigurationHash == configurationIdentity.Hash &&
        result.Run.CanonicalConfigurationJson == configurationIdentity.CanonicalJson &&
        result.Run.IdempotencyKey == request.IdempotencyKey;

    await resultStore.SavePreparedAsync(result, CancellationToken.None);
    var persistedEvidence = await resultStore.LoadPivotReplayEvidenceAsync(runId, CancellationToken.None);
    var replayPassed = false;
    var causalityPassed = false;
    try
    {
        var replayFrames = new SequentialBacktestKernel().Replay(
            candles,
            persistedEvidence.Pivots,
            specification.Parameters,
            CancellationToken.None);
        replayPassed = persistedEvidence.DatasetVersion == DatasetVersion &&
                       persistedEvidence.FeatureVersion == specification.FeatureVersion &&
                       persistedEvidence.Parameters == specification.Parameters &&
                       persistedEvidence.Pivots.SequenceEqual(result.Pivots) &&
                       replayFrames.Count == result.Frames.Count;
        causalityPassed = VerifyCausality(replayFrames, persistedEvidence.Pivots);
    }
    catch (InvalidDataException)
    {
        replayPassed = false;
        causalityPassed = false;
    }

    var executionCompleted = result.Run.Status == BacktestRunStatus.Completed;
    var assessment = R5DetectorExperimentEvaluator.Evaluate(
        specification,
        persistedEvidence.Pivots,
        new R5IntegrityGates(
            datasetIntegrity.Passed,
            configurationIdentityPassed,
            replayPassed,
            causalityPassed,
            executionCompleted));
    var metrics = DeterministicConfigurationHasher.Compute(JsonSerializer.Serialize(new
    {
        assessment.TrainingConfirmedPivotCount,
        assessment.ValidationConfirmedPivotCount,
        assessment.IntegrityPassed,
        DatasetIntegrityPassed = datasetIntegrity.Passed,
        ConfigurationIdentityPassed = configurationIdentityPassed,
        ReplayPassed = replayPassed,
        CausalityPassed = causalityPassed,
        ExecutionCompleted = executionCompleted,
        TotalConfirmedPivotCount = persistedEvidence.Pivots.Count,
        TradeCount = result.Metrics.TradeCount,
        result.Metrics.GrossPnl,
        result.Metrics.NetPnl,
        result.Metrics.SpreadCost,
        result.Metrics.CommissionCost,
        result.Metrics.SlippageCost,
        result.Metrics.SwapCost
    }, jsonOptions));
    var validation = new ValidationResult(
        validationResultId,
        experimentId,
        runId,
        specification.ValidationMethod,
        assessment.ValidationDecision,
        specification.TrainingFromUtc,
        specification.TrainingToUtc,
        specification.ValidationFromUtc,
        specification.ValidationToUtc,
        metrics.CanonicalJson,
        configurationIdentity.Hash,
        result.Run.CompletedAtUtc ?? throw new InvalidDataException("Completed run has no completion timestamp."));

    var limitations = new[]
    {
        specification.ProfitabilityDisclaimer,
        "No ITradeIntentStrategy was injected; zero trades, zero PnL, zero costs, and zero exposure are expected structural outputs.",
        "The holdout proves only detector presence under one fixed ruleset on one symbol, timeframe, and three-month dataset.",
        "No parameter search, comparator, optimization, risk model, sizing model, order simulation, or live-trading inference is authorized.",
        "The code commit identifies the checked-out base; the report also records whether the working tree contained uncommitted implementation changes."
    };
    var workingTreeDirty = repositoryState.IsDirty;
    var report = new
    {
        ReportVersion = "R5.REPORT.V1",
        ExperimentVersion = specification.Version,
        ResearchCommitSha = commitSha,
        WorkingTreeDirty = workingTreeDirty,
        RunId = runId,
        ExperimentId = experimentId,
        ClaimId = claimId,
        StrategyDefinitionId = strategyDefinitionId,
        StrategyVersionId = strategyVersionId,
        DatasetDefinitionId = datasetId,
        ValidationResultId = validationResultId,
        IdempotencyKey = request.IdempotencyKey,
        ConfigurationHash = configurationIdentity.Hash,
        ConfigurationHashAlgorithm = configurationIdentity.HashAlgorithm,
        Dataset = new
        {
            dataset.Name,
            dataset.Version,
            dataset.Symbol,
            dataset.Timeframe,
            dataset.FromUtc,
            dataset.ToUtc,
            dataset.CandleCount,
            dataset.HashAlgorithm,
            dataset.ContentHash,
            Integrity = datasetIntegrity
        },
        ResearchQuestion = new
        {
            specification.ClaimStatement,
            specification.NullHypothesis,
            InitialClaimStatus = specification.InitialClaimStatus,
            FinalClaimStatus = assessment.FinalClaimStatus,
            specification.ProfitabilityDisclaimer
        },
        Configuration = new
        {
            specification.Mode,
            specification.StrategyCode,
            specification.RulesetVersion,
            specification.FeatureVersion,
            specification.Parameters,
            specification.ExecutionModelVersion,
            CostModel = ExecutionCostModel.Zero,
            AmbiguityPolicy = IntrabarAmbiguityPolicy.StopFirst,
            specification.RandomSeed,
            specification.ParameterSearchSpace,
            specification.Comparator,
            specification.ValidationMethod,
            specification.TrainingFromUtc,
            specification.TrainingToUtc,
            specification.ValidationFromUtc,
            specification.ValidationToUtc,
            WarmupPolicy = "LOAD_FULL_DATASET_BEFORE_SPLIT; CLASSIFY_BY_CONFIRMATION_TIME_UTC"
        },
        Counts = new
        {
            TotalConfirmedPivotCount = persistedEvidence.Pivots.Count,
            assessment.TrainingConfirmedPivotCount,
            assessment.ValidationConfirmedPivotCount,
            TradeCount = result.Metrics.TradeCount
        },
        Execution = new
        {
            Status = result.Run.Status,
            TradeCount = result.Metrics.TradeCount,
            result.Metrics.GrossPnl,
            result.Metrics.NetPnl,
            result.Metrics.SpreadCost,
            result.Metrics.CommissionCost,
            result.Metrics.SlippageCost,
            result.Metrics.SwapCost,
            StructuralZeroTradeOutcome = result.Metrics.TradeCount == 0
        },
        Integrity = new
        {
            DatasetIntegrityPassed = datasetIntegrity.Passed,
            ConfigurationIdentityPassed = configurationIdentityPassed,
            ReplayPassed = replayPassed,
            CausalityPassed = causalityPassed,
            ExecutionCompleted = executionCompleted,
            OverallPassed = assessment.IntegrityPassed
        },
        ValidationDecision = assessment.ValidationDecision,
        Verdict = assessment.FinalClaimStatus,
        Limitations = limitations
    };
    var canonicalReport = DeterministicConfigurationHasher.Compute(JsonSerializer.Serialize(report, jsonOptions));
    var markdownReport = RenderMarkdown(
            report.ReportVersion,
            commitSha,
            workingTreeDirty,
            runId,
            experimentId,
            claimId,
            strategyDefinitionId,
            strategyVersionId,
            datasetId,
            validationResultId,
            request.IdempotencyKey,
            configurationIdentity.Hash,
            dataset,
            datasetIntegrity,
            specification,
            persistedEvidence.Pivots.Count,
            assessment,
            result,
            replayPassed,
            causalityPassed,
            configurationIdentityPassed,
            limitations);
    var reportPaths = await R5ReportArtifactWriter.WriteAsync(
        outputDirectory,
        canonicalReport.CanonicalJson + Environment.NewLine,
        markdownReport,
        CancellationToken.None);
    try
    {
        await resultStore.CompletePreparedAsync(result, CancellationToken.None);
        await catalog.SaveValidationAsync(validation, CancellationToken.None);
        await catalog.SetClaimStatusAsync(
            claimId,
            ResearchClaimStatus.Proposed,
            assessment.FinalClaimStatus,
            CancellationToken.None);
    }
    catch
    {
        R5ReportArtifactWriter.Delete(reportPaths);
        throw;
    }
    var reportCleanupCompleted = R5ReportArtifactWriter.Commit(reportPaths);

    Console.WriteLine(JsonSerializer.Serialize(new
    {
        Status = "R5_EXPERIMENT_COMPLETE",
        RunId = runId,
        ExperimentId = experimentId,
        ClaimId = claimId,
        StrategyVersionId = strategyVersionId,
        DatasetDefinitionId = datasetId,
        ValidationResultId = validationResultId,
        ConfigurationHash = configurationIdentity.Hash,
        IdempotencyKey = request.IdempotencyKey,
        TotalPivots = persistedEvidence.Pivots.Count,
        assessment.TrainingConfirmedPivotCount,
        assessment.ValidationConfirmedPivotCount,
        TradeCount = result.Metrics.TradeCount,
        Verdict = assessment.FinalClaimStatus,
        ReportCleanupCompleted = reportCleanupCompleted,
        JsonReport = reportPaths.JsonPath,
        MarkdownReport = reportPaths.MarkdownPath
    }, jsonOptions));
    return 0;
}
catch (Exception exception)
{
    var decision = R5DetectorExperimentFailureClassifier.Classify(exception.GetType().Name);
    Console.Error.WriteLine(JsonSerializer.Serialize(new
    {
        Status = "R5_EXPERIMENT_INCONCLUSIVE",
        ValidationDecision = decision,
        FailureType = exception.GetType().Name,
        Failure = "An integrity or execution gate failed. No supported or rejected claim was produced."
    }, jsonOptions));
    return 1;
}

static string RequiredArgument(string[] arguments, string name)
{
    var index = Array.IndexOf(arguments, name);
    if (index < 0 || index + 1 >= arguments.Length || string.IsNullOrWhiteSpace(arguments[index + 1]))
    {
        throw new ArgumentException($"Required argument {name} is missing.");
    }

    return arguments[index + 1];
}

static bool VerifyCausality(
    IReadOnlyList<BacktestFrame> frames,
    IReadOnlyList<Research.Domain.Pivots.PivotEvent> pivots)
{
    foreach (var frame in frames)
    {
        if (frame.AvailablePivots.Any(pivot => pivot.ConfirmationTimeUtc > frame.Candle.CloseTimeUtc))
        {
            return false;
        }
    }

    foreach (var pivot in pivots)
    {
        var confirmationFrame = frames.SingleOrDefault(frame => frame.Candle.CloseTimeUtc == pivot.ConfirmationTimeUtc);
        if (confirmationFrame is null || confirmationFrame.AvailablePivots.All(item => item.PivotId != pivot.PivotId))
        {
            return false;
        }

        if (frames.Where(frame => frame.Candle.CloseTimeUtc < pivot.ConfirmationTimeUtc)
            .Any(frame => frame.AvailablePivots.Any(item => item.PivotId == pivot.PivotId)))
        {
            return false;
        }
    }

    return true;
}

static string RenderMarkdown(
    string reportVersion,
    string commitSha,
    bool workingTreeDirty,
    Guid runId,
    Guid experimentId,
    Guid claimId,
    Guid strategyDefinitionId,
    Guid strategyVersionId,
    Guid datasetId,
    Guid validationResultId,
    string idempotencyKey,
    string configurationHash,
    DatasetDefinition dataset,
    R5DatasetIntegrityResult datasetIntegrity,
    R5DetectorExperimentSpecification specification,
    int totalPivots,
    R5DetectorExperimentAssessment assessment,
    BacktestResult result,
    bool replayPassed,
    bool causalityPassed,
    bool configurationIdentityPassed,
    IReadOnlyList<string> limitations)
{
    var text = new StringBuilder();
    text.AppendLine("# R5 First Real-Data JT-PIVOT Experiment Report");
    text.AppendLine();
    text.AppendLine($"- Report version: `{reportVersion}`");
    text.AppendLine($"- Research commit SHA: `{commitSha}`");
    text.AppendLine($"- Working tree dirty at execution: `{workingTreeDirty}`");
    text.AppendLine($"- RunId: `{runId}`");
    text.AppendLine($"- ExperimentId: `{experimentId}`");
    text.AppendLine($"- ClaimId: `{claimId}`");
    text.AppendLine($"- StrategyDefinitionId: `{strategyDefinitionId}`");
    text.AppendLine($"- StrategyVersionId: `{strategyVersionId}`");
    text.AppendLine($"- DatasetDefinitionId: `{datasetId}`");
    text.AppendLine($"- ValidationResultId: `{validationResultId}`");
    text.AppendLine($"- Idempotency key: `{idempotencyKey}`");
    text.AppendLine($"- Configuration SHA-256: `{configurationHash}`");
    text.AppendLine();
    text.AppendLine("## Research question");
    text.AppendLine();
    text.AppendLine(specification.ClaimStatement);
    text.AppendLine();
    text.AppendLine($"**Null hypothesis:** {specification.NullHypothesis}");
    text.AppendLine();
    text.AppendLine($"**Initial claim status:** `{specification.InitialClaimStatus}`  ");
    text.AppendLine($"**Final claim status:** `{assessment.FinalClaimStatus}`  ");
    text.AppendLine($"**Validation decision:** `{assessment.ValidationDecision}`");
    text.AppendLine();
    text.AppendLine($"> {specification.ProfitabilityDisclaimer}");
    text.AppendLine();
    text.AppendLine("## Frozen configuration");
    text.AppendLine();
    text.AppendLine($"- Mode: `{specification.Mode}`");
    text.AppendLine($"- Detector: `{specification.StrategyCode}/v{specification.RulesetVersion}`");
    text.AppendLine($"- Feature version: `{specification.FeatureVersion}`");
    text.AppendLine($"- Parameters: `{JsonSerializer.Serialize(specification.Parameters)}`");
    text.AppendLine($"- Execution model: `{specification.ExecutionModelVersion}`; zero costs; `StopFirst`; no seed");
    text.AppendLine($"- Search/comparator: `{specification.ParameterSearchSpace}` / `{specification.Comparator}`");
    text.AppendLine($"- Training: `[{specification.TrainingFromUtc:O}, {specification.TrainingToUtc:O})`");
    text.AppendLine($"- Validation: `[{specification.ValidationFromUtc:O}, {specification.ValidationToUtc:O})`");
    text.AppendLine("- Warm-up: full dataset loaded before split; membership uses `ConfirmationTimeUtc`");
    text.AppendLine();
    text.AppendLine("## Dataset integrity");
    text.AppendLine();
    text.AppendLine($"- Dataset: `{dataset.Name}` / `{dataset.Version}` / `{dataset.ContentHash}`");
    text.AppendLine($"- Candles: `{datasetIntegrity.CandleCount}`; first open `{datasetIntegrity.FirstOpenTimeUtc:O}`; last open `{datasetIntegrity.LastOpenTimeUtc:O}`");
    text.AppendLine($"- Duplicates/gaps/invalid OHLC: `{datasetIntegrity.DuplicateCount}` / `{datasetIntegrity.GapCount}` / `{datasetIntegrity.InvalidOhlcCount}`");
    text.AppendLine($"- Invalid interval count/source provenance: `{datasetIntegrity.InvalidIntervalCount}` / `{datasetIntegrity.SourceProvenanceMatches}`");
    text.AppendLine($"- Sequence/hash/manifest: `{datasetIntegrity.SequenceIsContiguous}` / `{datasetIntegrity.ContentHashReproduced}` / `{datasetIntegrity.ManifestMatches}`");
    text.AppendLine();
    text.AppendLine("## Results");
    text.AppendLine();
    text.AppendLine($"- Total confirmed pivots: `{totalPivots}`");
    text.AppendLine($"- Training confirmed pivots: `{assessment.TrainingConfirmedPivotCount}`");
    text.AppendLine($"- Validation confirmed pivots: `{assessment.ValidationConfirmedPivotCount}`");
    text.AppendLine($"- Trade count: `{result.Metrics.TradeCount}`");
    text.AppendLine($"- Gross/Net PnL: `{result.Metrics.GrossPnl.ToString(CultureInfo.InvariantCulture)}` / `{result.Metrics.NetPnl.ToString(CultureInfo.InvariantCulture)}`");
    text.AppendLine($"- Spread/commission/slippage/swap: `{result.Metrics.SpreadCost}` / `{result.Metrics.CommissionCost}` / `{result.Metrics.SlippageCost}` / `{result.Metrics.SwapCost}`");
    text.AppendLine();
    text.AppendLine("## Integrity and replay");
    text.AppendLine();
    text.AppendLine($"- Dataset integrity: `{datasetIntegrity.Passed}`");
    text.AppendLine($"- Configuration identity: `{configurationIdentityPassed}`");
    text.AppendLine($"- Persisted-evidence replay: `{replayPassed}`");
    text.AppendLine($"- Causality/prefix availability: `{causalityPassed}`");
    text.AppendLine($"- Overall integrity gate: `{assessment.IntegrityPassed}`");
    text.AppendLine();
    text.AppendLine("## Limitations");
    text.AppendLine();
    foreach (var limitation in limitations) text.AppendLine($"- {limitation}");
    return text.ToString();
}

file sealed class InMemoryCandleSource(IReadOnlyList<ResearchCandle> candles) : IHistoricalCandleSource
{
    public Task<IReadOnlyList<ResearchCandle>> LoadAsync(
        CandleRangeRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(candles);
    }
}

file sealed class SystemResearchClock : IResearchClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
