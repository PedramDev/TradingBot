using System.Text.Json;

namespace Research.Domain.Foundation;

public enum ResearchClaimStatus
{
    Proposed,
    Supported,
    Rejected,
    Inconclusive
}

public enum MetricScope
{
    Overall,
    Symbol,
    Timeframe,
    Session,
    Regime,
    CalendarYear
}

public enum ValidationDecision
{
    Passed,
    Failed,
    Inconclusive
}

public sealed record ResearchSource
{
    public ResearchSource(
        Guid sourceId,
        string name,
        string sourceType,
        string reference,
        string revision,
        string hashAlgorithm,
        string contentHash,
        DateTimeOffset retrievedAtUtc)
    {
        FoundationGuard.Id(sourceId, nameof(sourceId));
        FoundationGuard.Text(name, nameof(name));
        FoundationGuard.Text(sourceType, nameof(sourceType));
        FoundationGuard.Text(reference, nameof(reference));
        FoundationGuard.Text(revision, nameof(revision));
        FoundationGuard.Hash(hashAlgorithm, contentHash);
        FoundationGuard.Utc(retrievedAtUtc, nameof(retrievedAtUtc));
        SourceId = sourceId;
        Name = name;
        SourceType = sourceType;
        Reference = reference;
        Revision = revision;
        HashAlgorithm = hashAlgorithm;
        ContentHash = contentHash;
        RetrievedAtUtc = retrievedAtUtc;
    }

    public Guid SourceId { get; init; }
    public string Name { get; init; }
    public string SourceType { get; init; }
    public string Reference { get; init; }
    public string Revision { get; init; }
    public string HashAlgorithm { get; init; }
    public string ContentHash { get; init; }
    public DateTimeOffset RetrievedAtUtc { get; init; }
}

public sealed record ResearchClaim
{
    public ResearchClaim(
        Guid claimId,
        Guid sourceId,
        string statement,
        ResearchClaimStatus status,
        DateTimeOffset createdAtUtc)
    {
        FoundationGuard.Id(claimId, nameof(claimId));
        FoundationGuard.Id(sourceId, nameof(sourceId));
        FoundationGuard.Text(statement, nameof(statement));
        FoundationGuard.Utc(createdAtUtc, nameof(createdAtUtc));
        ClaimId = claimId;
        SourceId = sourceId;
        Statement = statement;
        Status = status;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid ClaimId { get; init; }
    public Guid SourceId { get; init; }
    public string Statement { get; init; }
    public ResearchClaimStatus Status { get; init; }
    public DateTimeOffset CreatedAtUtc { get; init; }
}

public sealed record StrategyDefinition
{
    public StrategyDefinition(Guid strategyDefinitionId, string strategyCode, string description, DateTimeOffset createdAtUtc)
    {
        FoundationGuard.Id(strategyDefinitionId, nameof(strategyDefinitionId));
        FoundationGuard.Text(strategyCode, nameof(strategyCode));
        FoundationGuard.Text(description, nameof(description));
        FoundationGuard.Utc(createdAtUtc, nameof(createdAtUtc));
        StrategyDefinitionId = strategyDefinitionId;
        StrategyCode = strategyCode;
        Description = description;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid StrategyDefinitionId { get; init; }
    public string StrategyCode { get; init; }
    public string Description { get; init; }
    public DateTimeOffset CreatedAtUtc { get; init; }
}

public sealed record StrategyVersion
{
    public StrategyVersion(
        Guid strategyVersionId,
        Guid strategyDefinitionId,
        int version,
        string canonicalDefinitionJson,
        string definitionHash,
        DateTimeOffset createdAtUtc)
    {
        FoundationGuard.Id(strategyVersionId, nameof(strategyVersionId));
        FoundationGuard.Id(strategyDefinitionId, nameof(strategyDefinitionId));
        if (version <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(version));
        }

        FoundationGuard.Json(canonicalDefinitionJson, nameof(canonicalDefinitionJson));
        FoundationGuard.Sha256(definitionHash, nameof(definitionHash));
        FoundationGuard.Utc(createdAtUtc, nameof(createdAtUtc));
        StrategyVersionId = strategyVersionId;
        StrategyDefinitionId = strategyDefinitionId;
        Version = version;
        CanonicalDefinitionJson = canonicalDefinitionJson;
        DefinitionHash = definitionHash;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid StrategyVersionId { get; init; }
    public Guid StrategyDefinitionId { get; init; }
    public int Version { get; init; }
    public string CanonicalDefinitionJson { get; init; }
    public string DefinitionHash { get; init; }
    public DateTimeOffset CreatedAtUtc { get; init; }
}

public sealed record DatasetDefinition
{
    public DatasetDefinition(
        Guid datasetDefinitionId,
        Guid sourceId,
        string name,
        string version,
        string symbol,
        string timeframe,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        long candleCount,
        string canonicalManifestJson,
        string hashAlgorithm,
        string contentHash,
        DateTimeOffset createdAtUtc)
    {
        FoundationGuard.Id(datasetDefinitionId, nameof(datasetDefinitionId));
        FoundationGuard.Id(sourceId, nameof(sourceId));
        FoundationGuard.Text(name, nameof(name));
        FoundationGuard.Text(version, nameof(version));
        FoundationGuard.Text(symbol, nameof(symbol));
        FoundationGuard.Text(timeframe, nameof(timeframe));
        FoundationGuard.Range(fromUtc, toUtc, nameof(toUtc));
        if (candleCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(candleCount));
        }

        FoundationGuard.Json(canonicalManifestJson, nameof(canonicalManifestJson));
        FoundationGuard.Hash(hashAlgorithm, contentHash);
        FoundationGuard.Utc(createdAtUtc, nameof(createdAtUtc));
        DatasetDefinitionId = datasetDefinitionId;
        SourceId = sourceId;
        Name = name;
        Version = version;
        Symbol = symbol;
        Timeframe = timeframe;
        FromUtc = fromUtc;
        ToUtc = toUtc;
        CandleCount = candleCount;
        CanonicalManifestJson = canonicalManifestJson;
        HashAlgorithm = hashAlgorithm;
        ContentHash = contentHash;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid DatasetDefinitionId { get; init; }
    public Guid SourceId { get; init; }
    public string Name { get; init; }
    public string Version { get; init; }
    public string Symbol { get; init; }
    public string Timeframe { get; init; }
    public DateTimeOffset FromUtc { get; init; }
    public DateTimeOffset ToUtc { get; init; }
    public long CandleCount { get; init; }
    public string CanonicalManifestJson { get; init; }
    public string HashAlgorithm { get; init; }
    public string ContentHash { get; init; }
    public DateTimeOffset CreatedAtUtc { get; init; }
}

public sealed record Experiment
{
    public Experiment(
        Guid experimentId,
        Guid claimId,
        Guid strategyVersionId,
        Guid datasetDefinitionId,
        string name,
        string objective,
        string canonicalParametersJson,
        DateTimeOffset createdAtUtc)
    {
        FoundationGuard.Id(experimentId, nameof(experimentId));
        FoundationGuard.Id(claimId, nameof(claimId));
        FoundationGuard.Id(strategyVersionId, nameof(strategyVersionId));
        FoundationGuard.Id(datasetDefinitionId, nameof(datasetDefinitionId));
        FoundationGuard.Text(name, nameof(name));
        FoundationGuard.Text(objective, nameof(objective));
        FoundationGuard.Json(canonicalParametersJson, nameof(canonicalParametersJson));
        FoundationGuard.Utc(createdAtUtc, nameof(createdAtUtc));
        ExperimentId = experimentId;
        ClaimId = claimId;
        StrategyVersionId = strategyVersionId;
        DatasetDefinitionId = datasetDefinitionId;
        Name = name;
        Objective = objective;
        CanonicalParametersJson = canonicalParametersJson;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid ExperimentId { get; init; }
    public Guid ClaimId { get; init; }
    public Guid StrategyVersionId { get; init; }
    public Guid DatasetDefinitionId { get; init; }
    public string Name { get; init; }
    public string Objective { get; init; }
    public string CanonicalParametersJson { get; init; }
    public DateTimeOffset CreatedAtUtc { get; init; }
}

public sealed record BacktestMetric
{
    public BacktestMetric(
        Guid backtestMetricId,
        Guid runId,
        string metricVersion,
        string name,
        decimal? value,
        string unit,
        MetricScope scope,
        string? symbol,
        string? timeframe,
        string? session,
        string? regime,
        int? calendarYear,
        DateTimeOffset calculatedAtUtc)
    {
        FoundationGuard.Id(backtestMetricId, nameof(backtestMetricId));
        FoundationGuard.Id(runId, nameof(runId));
        FoundationGuard.Text(metricVersion, nameof(metricVersion));
        FoundationGuard.Text(name, nameof(name));
        FoundationGuard.Text(unit, nameof(unit));
        FoundationGuard.Utc(calculatedAtUtc, nameof(calculatedAtUtc));
        BacktestMetricId = backtestMetricId;
        RunId = runId;
        MetricVersion = metricVersion;
        Name = name;
        Value = value;
        Unit = unit;
        Scope = scope;
        Symbol = symbol;
        Timeframe = timeframe;
        Session = session;
        Regime = regime;
        CalendarYear = calendarYear;
        CalculatedAtUtc = calculatedAtUtc;
    }

    public Guid BacktestMetricId { get; init; }
    public Guid RunId { get; init; }
    public string MetricVersion { get; init; }
    public string Name { get; init; }
    public decimal? Value { get; init; }
    public string Unit { get; init; }
    public MetricScope Scope { get; init; }
    public string? Symbol { get; init; }
    public string? Timeframe { get; init; }
    public string? Session { get; init; }
    public string? Regime { get; init; }
    public int? CalendarYear { get; init; }
    public DateTimeOffset CalculatedAtUtc { get; init; }
}

public sealed record ValidationResult
{
    public ValidationResult(
        Guid validationResultId,
        Guid experimentId,
        Guid runId,
        string method,
        ValidationDecision decision,
        DateTimeOffset trainingFromUtc,
        DateTimeOffset trainingToUtc,
        DateTimeOffset validationFromUtc,
        DateTimeOffset validationToUtc,
        string metricsJson,
        string configurationHash,
        DateTimeOffset createdAtUtc)
    {
        FoundationGuard.Id(validationResultId, nameof(validationResultId));
        FoundationGuard.Id(experimentId, nameof(experimentId));
        FoundationGuard.Id(runId, nameof(runId));
        FoundationGuard.Text(method, nameof(method));
        FoundationGuard.Range(trainingFromUtc, trainingToUtc, nameof(trainingToUtc));
        FoundationGuard.Range(validationFromUtc, validationToUtc, nameof(validationToUtc));
        if (validationFromUtc < trainingToUtc)
        {
            throw new ArgumentOutOfRangeException(nameof(validationFromUtc), "Validation must not overlap training.");
        }

        FoundationGuard.Json(metricsJson, nameof(metricsJson));
        FoundationGuard.Sha256(configurationHash, nameof(configurationHash));
        FoundationGuard.Utc(createdAtUtc, nameof(createdAtUtc));
        ValidationResultId = validationResultId;
        ExperimentId = experimentId;
        RunId = runId;
        Method = method;
        Decision = decision;
        TrainingFromUtc = trainingFromUtc;
        TrainingToUtc = trainingToUtc;
        ValidationFromUtc = validationFromUtc;
        ValidationToUtc = validationToUtc;
        MetricsJson = metricsJson;
        ConfigurationHash = configurationHash;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid ValidationResultId { get; init; }
    public Guid ExperimentId { get; init; }
    public Guid RunId { get; init; }
    public string Method { get; init; }
    public ValidationDecision Decision { get; init; }
    public DateTimeOffset TrainingFromUtc { get; init; }
    public DateTimeOffset TrainingToUtc { get; init; }
    public DateTimeOffset ValidationFromUtc { get; init; }
    public DateTimeOffset ValidationToUtc { get; init; }
    public string MetricsJson { get; init; }
    public string ConfigurationHash { get; init; }
    public DateTimeOffset CreatedAtUtc { get; init; }
}

internal static class FoundationGuard
{
    public static void Id(Guid value, string name)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("Identifier is required.", name);
        }
    }

    public static void Text(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Value is required.", name);
        }
    }

    public static void Utc(DateTimeOffset value, string name)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must use UTC offset.", name);
        }
    }

    public static void Range(DateTimeOffset fromUtc, DateTimeOffset toUtc, string name)
    {
        Utc(fromUtc, nameof(fromUtc));
        Utc(toUtc, name);
        if (toUtc <= fromUtc)
        {
            throw new ArgumentOutOfRangeException(name);
        }
    }

    public static void Json(string value, string name)
    {
        Text(value, name);
        using var _ = JsonDocument.Parse(value);
    }

    public static void Hash(string algorithm, string value)
    {
        Text(algorithm, nameof(algorithm));
        Text(value, nameof(value));
    }

    public static void Sha256(string value, string name)
    {
        if (value.Length != 64 || value.Any(character => !char.IsAsciiHexDigit(character) || char.IsAsciiLetterUpper(character)))
        {
            throw new ArgumentException("SHA-256 hash must be 64 lowercase hexadecimal characters.", name);
        }
    }
}
