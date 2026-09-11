using Research.Domain.Foundation;

namespace Research.Domain.Tests;

public sealed class ResearchFoundationTests
{
    private static readonly DateTimeOffset UtcNow = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FoundationRecords_WhenMetadataIsValid_PreserveReproducibleIdentity()
    {
        var sourceId = Guid.NewGuid();
        var claimId = Guid.NewGuid();
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var datasetId = Guid.NewGuid();
        var experimentId = Guid.NewGuid();
        var runId = Guid.NewGuid();

        var source = new ResearchSource(
            sourceId, "Exchange archive", "MarketData", "provider://candles", "revision-7",
            "SHA-256", new string('a', 64), UtcNow);
        var claim = new ResearchClaim(
            claimId, sourceId, "MACD confirmation improves pivot quality.", ResearchClaimStatus.Proposed, UtcNow);
        var definition = new StrategyDefinition(
            definitionId, "JT-PIVOT-001", "Deterministic pivot detector", UtcNow);
        var version = new StrategyVersion(
            versionId, definitionId, 1, "{\"rule\":\"pivot\"}", new string('b', 64), UtcNow);
        var dataset = new DatasetDefinition(
            datasetId, sourceId, "btc-m15", "v1", "BTCUSDT", "M15", UtcNow, UtcNow.AddDays(1),
            96, "{\"candles\":96}", "SHA-256", new string('c', 64), UtcNow);
        var experiment = new Experiment(
            experimentId, claimId, versionId, datasetId, "Pivot confirmation ablation",
            "Measure confirmation-condition effect.", "{\"variants\":[\"base\",\"macd\"]}", UtcNow);
        var metric = new BacktestMetric(
            Guid.NewGuid(), runId, "1", "Expectancy", 0.25m, "R", MetricScope.Overall,
            null, null, null, null, null, UtcNow);
        var validation = new ValidationResult(
            Guid.NewGuid(), experimentId, runId, "Holdout", ValidationDecision.Inconclusive,
            UtcNow, UtcNow.AddHours(12), UtcNow.AddHours(12), UtcNow.AddDays(1),
            "{\"Expectancy\":0.25}", new string('d', 64), UtcNow);

        Assert.Equal(sourceId, source.SourceId);
        Assert.Equal(claimId, claim.ClaimId);
        Assert.Equal("JT-PIVOT-001", definition.StrategyCode);
        Assert.Equal(versionId, experiment.StrategyVersionId);
        Assert.Equal(96, dataset.CandleCount);
        Assert.Equal(MetricScope.Overall, metric.Scope);
        Assert.Equal(ValidationDecision.Inconclusive, validation.Decision);
    }

    [Fact]
    public void StrategyVersion_IsImmutableDomainValue()
    {
        var property = typeof(StrategyVersion).GetProperty(nameof(StrategyVersion.CanonicalDefinitionJson));

        Assert.NotNull(property);
        Assert.False(property!.CanWrite && property.SetMethod!.ReturnParameter.GetRequiredCustomModifiers().Length == 0);
    }

    [Fact]
    public void ValidationResult_WhenValidationOverlapsTraining_Throws()
    {
        var start = UtcNow;

        Assert.Throws<ArgumentOutOfRangeException>(() => new ValidationResult(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Holdout", ValidationDecision.Passed,
            start, start.AddHours(12), start.AddHours(6), start.AddDays(1), "{}", new string('a', 64), start));
    }

    [Fact]
    public void FoundationRecords_WhenTimestampIsNotUtc_Throw()
    {
        var local = UtcNow.ToOffset(TimeSpan.FromHours(2));

        Assert.Throws<ArgumentException>(() => new ResearchSource(
            Guid.NewGuid(), "Source", "Article", "ref", "v1", "SHA-256", new string('a', 64), local));
    }
}
