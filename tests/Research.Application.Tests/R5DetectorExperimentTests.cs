using Research.Application.Backtesting;
using Research.Application.Experiments;
using Research.Application.MarketData;
using Research.Contracts;
using Research.Domain.Backtesting;
using Research.Domain.Foundation;
using Research.Domain.MarketData;
using Research.Domain.Pivots;

namespace Research.Application.Tests;

public sealed class R5DetectorExperimentTests
{
    [Fact]
    public void DatasetIntegrity_WhenIntervalsAreNotExpectedDuration_FailsClosed()
    {
        var source = Source();
        var candles = new[]
        {
            Candle(0, Utc(0, 0), Utc(0, 10)),
            Candle(1, Utc(0, 10), Utc(0, 20))
        };
        var dataset = Dataset(source, candles);

        var result = R5DatasetIntegrityValidator.Validate(
            dataset,
            source,
            candles,
            Expected(dataset, source, TimeSpan.FromMinutes(15)));

        Assert.False(result.Passed);
        Assert.Equal(2, result.InvalidIntervalCount);
        Assert.Contains("interval-duration", result.Failures);
    }

    [Fact]
    public void DatasetIntegrity_WhenSourceProvenanceDiffers_FailsClosed()
    {
        var source = Source();
        var candles = new[]
        {
            Candle(0, Utc(0, 0), Utc(0, 15)),
            Candle(1, Utc(0, 15), Utc(0, 30))
        };
        var dataset = Dataset(source, candles);
        var unexpectedSource = source with { ContentHash = new string('f', 64) };

        var result = R5DatasetIntegrityValidator.Validate(
            dataset,
            unexpectedSource,
            candles,
            Expected(dataset, source, TimeSpan.FromMinutes(15)));

        Assert.False(result.Passed);
        Assert.False(result.SourceProvenanceMatches);
        Assert.Contains("source-provenance", result.Failures);
    }

    [Fact]
    public void ComputeConfigurationIdentity_ExcludesRunAndIdempotencyIdentity()
    {
        var specification = R5DetectorExperimentSpecification.Approved;
        var first = Request(Guid.NewGuid(), "first", specification);
        var retry = Request(Guid.NewGuid(), "retry", specification);

        var firstIdentity = ResearchBacktestEngine.ComputeConfigurationIdentity(first, null);
        var retryIdentity = ResearchBacktestEngine.ComputeConfigurationIdentity(retry, null);

        Assert.Equal(firstIdentity.Hash, retryIdentity.Hash);
        Assert.Equal(firstIdentity.CanonicalJson, retryIdentity.CanonicalJson);
    }

    [Fact]
    public void ApprovedSpecification_FreezesOwnerApprovedDetectorOnlyConfiguration()
    {
        var specification = R5DetectorExperimentSpecification.Approved;

        Assert.Equal("DETECTOR_ONLY", specification.Mode);
        Assert.Equal("JT-PIVOT-001", specification.StrategyCode);
        Assert.Equal(1, specification.RulesetVersion);
        Assert.Equal("JT-PIVOT-001-FEATURES-V1", specification.FeatureVersion);
        Assert.Equal("deterministic-ohlc-v1", specification.ExecutionModelVersion);
        Assert.Equal("CHRONOLOGICAL_HOLDOUT_V1", specification.ValidationMethod);
        Assert.Equal("NONE", specification.ParameterSearchSpace);
        Assert.Equal("NONE", specification.Comparator);
        Assert.Null(specification.RandomSeed);
        Assert.Equal(3, specification.Parameters.LeftWindow);
        Assert.Equal(3, specification.Parameters.RightWindow);
        Assert.Equal(0.38m, specification.Parameters.MinimumRetracement);
        Assert.Equal(12, specification.Parameters.MacdFast);
        Assert.Equal(26, specification.Parameters.MacdSlow);
        Assert.Equal(9, specification.Parameters.MacdSignal);
        Assert.Equal(TiePolicy.RejectTies, specification.Parameters.TiePolicy);
        Assert.Equal(OutsideBarPolicy.Reject, specification.Parameters.OutsideBarPolicy);
        Assert.Equal(new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero), specification.TrainingFromUtc);
        Assert.Equal(new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero), specification.ValidationFromUtc);
        Assert.Equal(new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero), specification.ValidationToUtc);
        Assert.Equal(1, specification.MinimumSupportingEventCount);
        Assert.Equal(ResearchClaimStatus.Proposed, specification.InitialClaimStatus);
        Assert.Contains("NOT a profitability experiment", specification.ProfitabilityDisclaimer, StringComparison.Ordinal);
    }

    [Fact]
    public void Evaluate_WhenValidationHasConfirmedPivotAndIntegrityPasses_ReturnsSupported()
    {
        var specification = R5DetectorExperimentSpecification.Approved;
        var pivots = new[]
        {
            Pivot(Guid.NewGuid(), specification.TrainingFromUtc.AddDays(1)),
            Pivot(Guid.NewGuid(), specification.ValidationFromUtc),
            Pivot(Guid.NewGuid(), specification.ValidationToUtc)
        };

        var result = R5DetectorExperimentEvaluator.Evaluate(
            specification,
            pivots,
            new R5IntegrityGates(true, true, true, true, true));

        Assert.Equal(1, result.TrainingConfirmedPivotCount);
        Assert.Equal(1, result.ValidationConfirmedPivotCount);
        Assert.Equal(ResearchClaimStatus.Supported, result.FinalClaimStatus);
        Assert.Equal(ValidationDecision.Passed, result.ValidationDecision);
    }

    [Fact]
    public void Evaluate_WhenValidationHasNoConfirmedPivotAndIntegrityPasses_ReturnsRejected()
    {
        var specification = R5DetectorExperimentSpecification.Approved;

        var result = R5DetectorExperimentEvaluator.Evaluate(
            specification,
            [Pivot(Guid.NewGuid(), specification.TrainingFromUtc.AddDays(1))],
            new R5IntegrityGates(true, true, true, true, true));

        Assert.Equal(0, result.ValidationConfirmedPivotCount);
        Assert.Equal(ResearchClaimStatus.Rejected, result.FinalClaimStatus);
        Assert.Equal(ValidationDecision.Failed, result.ValidationDecision);
    }

    [Theory]
    [InlineData(false, true, true, true, true)]
    [InlineData(true, false, true, true, true)]
    [InlineData(true, true, false, true, true)]
    [InlineData(true, true, true, false, true)]
    [InlineData(true, true, true, true, false)]
    public void Evaluate_WhenAnyIntegrityGateFails_ReturnsInconclusive(
        bool datasetIntegrity,
        bool configurationIdentity,
        bool replay,
        bool causality,
        bool executionComplete)
    {
        var specification = R5DetectorExperimentSpecification.Approved;

        var result = R5DetectorExperimentEvaluator.Evaluate(
            specification,
            [Pivot(Guid.NewGuid(), specification.ValidationFromUtc)],
            new R5IntegrityGates(datasetIntegrity, configurationIdentity, replay, causality, executionComplete));

        Assert.Equal(ResearchClaimStatus.Inconclusive, result.FinalClaimStatus);
        Assert.Equal(ValidationDecision.Inconclusive, result.ValidationDecision);
    }

    [Theory]
    [InlineData("dataset")]
    [InlineData("configuration")]
    [InlineData("replay")]
    [InlineData("execution")]
    public void FailureClassifier_WhenIntegrityExecutionCannotComplete_ReturnsInconclusive(string failure)
    {
        var result = R5DetectorExperimentFailureClassifier.Classify(failure);

        Assert.Equal(ValidationDecision.Inconclusive, result);
    }

    private static PivotEvent Pivot(Guid id, DateTimeOffset confirmationTimeUtc) => new(
        id,
        JtPivotRuleset.StrategyCode,
        JtPivotRuleset.RulesetVersion,
        "XAUTUSDT",
        "M15",
        PivotKind.High,
        PivotLevel.Minor,
        1,
        2,
        confirmationTimeUtc.AddMinutes(-45),
        confirmationTimeUtc,
        1m,
        null,
        null);

    private static ResearchBacktestRequest Request(
        Guid runId,
        string idempotencyKey,
        R5DetectorExperimentSpecification specification) => new(
            runId,
            idempotencyKey,
            Guid.Parse("2b0f6e76-2f9d-40ca-9f62-4f387b2c3ec4"),
            Guid.Parse("286872b9-702f-4c4c-a22c-0070954bcd93"),
            Guid.Parse("de0166dd-a807-5ac6-bb96-836c156ced3e"),
            "XAUTUSDT",
            "M15",
            specification.TrainingFromUtc,
            specification.ValidationToUtc,
            "binance-spot-xautusdt-15m-20260601-20260901-v1",
            specification.FeatureVersion,
            specification.Parameters,
            specification.RandomSeed)
        {
            ExecutionModelVersion = specification.ExecutionModelVersion,
            CostModel = ExecutionCostModel.Zero,
            AmbiguityPolicy = IntrabarAmbiguityPolicy.StopFirst
        };

    private static ResearchSource Source() => new(
        Guid.Parse("c2f6cff3-34af-5748-a30e-f269ddfda96c"),
        "Archive",
        "MarketDataArchive",
        "https://provider.example/",
        "v1",
        "SHA-256",
        new string('a', 64),
        Utc(1, 0));

    private static DatasetDefinition Dataset(ResearchSource source, IReadOnlyList<ResearchCandle> candles)
    {
        var hash = BinanceArchiveDatasetBuilder.ComputeCanonicalContentHash(candles);
        return new DatasetDefinition(
            Guid.Parse("de0166dd-a807-5ac6-bb96-836c156ced3e"),
            source.SourceId,
            "Dataset",
            "dataset-v1",
            "XAUTUSDT",
            "M15",
            candles[0].OpenTimeUtc,
            candles[^1].CloseTimeUtc,
            candles.Count,
            $"{{\"contentHash\":\"{hash}\",\"candleCount\":{candles.Count},\"symbol\":\"XAUTUSDT\",\"timeframe\":\"M15\"}}",
            "SHA-256",
            hash,
            Utc(1, 0));
    }

    private static R5DatasetExpectedIdentity Expected(
        DatasetDefinition dataset,
        ResearchSource source,
        TimeSpan interval) => new(
            dataset.DatasetDefinitionId,
            dataset.SourceId,
            dataset.Name,
            dataset.Version,
            dataset.Symbol,
            dataset.Timeframe,
            dataset.FromUtc,
            dataset.ToUtc,
            dataset.CandleCount,
            dataset.HashAlgorithm,
            dataset.ContentHash,
            source.Name,
            source.SourceType,
            source.Reference,
            source.Revision,
            source.HashAlgorithm,
            source.ContentHash,
            interval);

    private static ResearchCandle Candle(long sequence, DateTimeOffset open, DateTimeOffset close) => new(
        "XAUTUSDT", "M15", sequence, open, close, 10m, 12m, 9m, 11m, 1m, "dataset-v1");

    private static DateTimeOffset Utc(int hour, int minute) =>
        new(2026, 1, 1, hour, minute, 0, TimeSpan.Zero);
}
