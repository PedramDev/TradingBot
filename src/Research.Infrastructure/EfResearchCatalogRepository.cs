using Microsoft.EntityFrameworkCore;
using System.Text.Json.Nodes;
using Research.Contracts;
using Research.Domain.Foundation;
using Research.Infrastructure.Persistence;
using Research.Infrastructure.Persistence.Entities;

namespace Research.Infrastructure.Repositories;

public sealed class EfResearchCatalogRepository(ResearchDbContext dbContext) : IResearchCatalogRepository
{
    public async Task SaveFoundationAsync(ResearchFoundationBundle bundle, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        cancellationToken.ThrowIfCancellationRequested();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await AcquireLocksAsync(FoundationIdentities(bundle), cancellationToken);
        var existing = await LoadExistingAsync(bundle, cancellationToken);
        if (existing.Count != 0)
        {
            if (existing.Count == 6 && ExistingMatches(existing, bundle))
            {
                return;
            }

            throw new InvalidOperationException("Foundation identity already exists with different or incomplete content.");
        }

        dbContext.ResearchSources.Add(Map(bundle.Source));
        dbContext.ResearchClaims.Add(Map(bundle.Claim));
        dbContext.StrategyDefinitions.Add(Map(bundle.StrategyDefinition));
        dbContext.StrategyVersions.Add(Map(bundle.StrategyVersion));
        dbContext.DatasetDefinitions.Add(Map(bundle.DatasetDefinition));
        dbContext.Experiments.Add(Map(bundle.Experiment));
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task AttachExperimentToAcceptedDatasetAsync(
        ResearchFoundationBundle bundle,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        cancellationToken.ThrowIfCancellationRequested();
        ValidateAttachmentRelationships(bundle);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await AcquireLocksAsync(FoundationIdentities(bundle), cancellationToken);

        var existingDataset = await dbContext.DatasetDefinitions.AsNoTracking().SingleOrDefaultAsync(
            item => item.DatasetDefinitionId == bundle.DatasetDefinition.DatasetDefinitionId,
            cancellationToken);
        if (existingDataset is null)
        {
            throw new InvalidOperationException("The accepted dataset must already exist before attaching an experiment.");
        }

        EntityMatches(existingDataset, Map(bundle.DatasetDefinition));
        var datasetSourceExists = await dbContext.ResearchSources.AsNoTracking().AnyAsync(
            item => item.SourceId == existingDataset.SourceId,
            cancellationToken);
        if (!datasetSourceExists)
        {
            throw new InvalidOperationException("The accepted dataset source is missing.");
        }

        var existing = await LoadAttachedExperimentExistingAsync(bundle, cancellationToken);
        if (existing.Count != 0)
        {
            if (existing.Count == 5 && AttachedExperimentMatches(existing, bundle))
            {
                return;
            }

            throw new InvalidOperationException(
                "Attached experiment identity already exists with different or incomplete content.");
        }

        dbContext.ResearchSources.Add(Map(bundle.Source));
        dbContext.ResearchClaims.Add(Map(bundle.Claim));
        dbContext.StrategyDefinitions.Add(Map(bundle.StrategyDefinition));
        dbContext.StrategyVersions.Add(Map(bundle.StrategyVersion));
        dbContext.Experiments.Add(Map(bundle.Experiment));
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task SetClaimStatusAsync(
        Guid claimId,
        ResearchClaimStatus expectedStatus,
        ResearchClaimStatus finalStatus,
        CancellationToken cancellationToken)
    {
        if (claimId == Guid.Empty)
        {
            throw new ArgumentException("Claim ID must not be empty.", nameof(claimId));
        }

        if (!Enum.IsDefined(expectedStatus) ||
            !Enum.IsDefined(finalStatus) ||
            expectedStatus != ResearchClaimStatus.Proposed ||
            finalStatus == ResearchClaimStatus.Proposed)
        {
            throw new ArgumentException("Only a Proposed claim may transition to a terminal status.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await AcquireLocksAsync([$"claim-id:{claimId:N}"], cancellationToken);
        var claim = await dbContext.ResearchClaims.SingleOrDefaultAsync(
            item => item.ClaimId == claimId,
            cancellationToken) ?? throw new InvalidOperationException("The research claim does not exist.");
        if (claim.Status == finalStatus)
        {
            return;
        }

        if (claim.Status != expectedStatus)
        {
            throw new InvalidOperationException(
                $"Research claim status is {claim.Status}; expected {expectedStatus} before transition to {finalStatus}.");
        }

        claim.Status = finalStatus;
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task SaveValidationAsync(ValidationResult validationResult, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(validationResult);
        cancellationToken.ThrowIfCancellationRequested();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await AcquireLocksAsync(
            [
                $"validation-id:{validationResult.ValidationResultId:N}",
                $"validation-natural:{validationResult.ExperimentId:N}:{validationResult.RunId:N}:{validationResult.Method}:{validationResult.ConfigurationHash}"
            ],
            cancellationToken);
        var existing = await dbContext.ValidationResults.AsNoTracking()
            .Where(item =>
                item.ValidationResultId == validationResult.ValidationResultId ||
                (item.ExperimentId == validationResult.ExperimentId &&
                 item.RunId == validationResult.RunId &&
                 item.Method == validationResult.Method &&
                 item.ConfigurationHash == validationResult.ConfigurationHash))
            .Take(2)
            .ToListAsync(cancellationToken);
        if (existing.Count != 0)
        {
            var match = existing.Count == 1 ? existing[0] : null;
            if (match is not null &&
                match.ExperimentId == validationResult.ExperimentId &&
                match.RunId == validationResult.RunId &&
                match.Method == validationResult.Method &&
                match.Decision == validationResult.Decision &&
                match.TrainingFromUtc == validationResult.TrainingFromUtc &&
                match.TrainingToUtc == validationResult.TrainingToUtc &&
                match.ValidationFromUtc == validationResult.ValidationFromUtc &&
                match.ValidationToUtc == validationResult.ValidationToUtc &&
                JsonNode.DeepEquals(JsonNode.Parse(match.MetricsJson), JsonNode.Parse(validationResult.MetricsJson)) &&
                match.ConfigurationHash == validationResult.ConfigurationHash)
            {
                return;
            }

            throw new InvalidOperationException("Validation identity already exists with different content.");
        }

        dbContext.ValidationResults.Add(Map(validationResult));
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task AcquireLocksAsync(IEnumerable<string> identities, CancellationToken cancellationToken)
    {
        foreach (var identity in identities.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({identity}, 0))",
                cancellationToken);
        }
    }

    private static IEnumerable<string> FoundationIdentities(ResearchFoundationBundle bundle)
    {
        yield return $"source-id:{bundle.Source.SourceId:N}";
        yield return $"source-natural:{Encode(bundle.Source.Reference, bundle.Source.Revision, bundle.Source.ContentHash)}";
        yield return $"claim-id:{bundle.Claim.ClaimId:N}";
        yield return $"strategy-definition-id:{bundle.StrategyDefinition.StrategyDefinitionId:N}";
        yield return $"strategy-code:{bundle.StrategyDefinition.StrategyCode}";
        yield return $"strategy-version-id:{bundle.StrategyVersion.StrategyVersionId:N}";
        yield return $"strategy-version-natural:{bundle.StrategyVersion.StrategyDefinitionId:N}:{bundle.StrategyVersion.Version}";
        yield return $"strategy-version-hash:{bundle.StrategyVersion.DefinitionHash}";
        yield return $"dataset-id:{bundle.DatasetDefinition.DatasetDefinitionId:N}";
        yield return $"dataset-natural:{Encode(bundle.DatasetDefinition.Name, bundle.DatasetDefinition.Version)}";
        yield return $"experiment-id:{bundle.Experiment.ExperimentId:N}";
    }

    private static string Encode(params string[] values) =>
        string.Concat(values.Select(value => $"{value.Length}:{value}"));

    private async Task<List<object>> LoadExistingAsync(
        ResearchFoundationBundle bundle,
        CancellationToken cancellationToken)
    {
        var existing = new List<object>(6);
        AddIfPresent(existing, await dbContext.ResearchSources.AsNoTracking().SingleOrDefaultAsync(
            item => item.SourceId == bundle.Source.SourceId, cancellationToken));
        AddIfPresent(existing, await dbContext.ResearchClaims.AsNoTracking().SingleOrDefaultAsync(
            item => item.ClaimId == bundle.Claim.ClaimId, cancellationToken));
        AddIfPresent(existing, await dbContext.StrategyDefinitions.AsNoTracking().SingleOrDefaultAsync(
            item => item.StrategyDefinitionId == bundle.StrategyDefinition.StrategyDefinitionId, cancellationToken));
        AddIfPresent(existing, await dbContext.StrategyVersions.AsNoTracking().SingleOrDefaultAsync(
            item => item.StrategyVersionId == bundle.StrategyVersion.StrategyVersionId, cancellationToken));
        AddIfPresent(existing, await dbContext.DatasetDefinitions.AsNoTracking().SingleOrDefaultAsync(
            item => item.DatasetDefinitionId == bundle.DatasetDefinition.DatasetDefinitionId, cancellationToken));
        AddIfPresent(existing, await dbContext.Experiments.AsNoTracking().SingleOrDefaultAsync(
            item => item.ExperimentId == bundle.Experiment.ExperimentId, cancellationToken));
        return existing;
    }

    private async Task<List<object>> LoadAttachedExperimentExistingAsync(
        ResearchFoundationBundle bundle,
        CancellationToken cancellationToken)
    {
        var existing = new List<object>(5);
        AddIfPresent(existing, await dbContext.ResearchSources.AsNoTracking().SingleOrDefaultAsync(
            item => item.SourceId == bundle.Source.SourceId, cancellationToken));
        AddIfPresent(existing, await dbContext.ResearchClaims.AsNoTracking().SingleOrDefaultAsync(
            item => item.ClaimId == bundle.Claim.ClaimId, cancellationToken));
        AddIfPresent(existing, await dbContext.StrategyDefinitions.AsNoTracking().SingleOrDefaultAsync(
            item => item.StrategyDefinitionId == bundle.StrategyDefinition.StrategyDefinitionId, cancellationToken));
        AddIfPresent(existing, await dbContext.StrategyVersions.AsNoTracking().SingleOrDefaultAsync(
            item => item.StrategyVersionId == bundle.StrategyVersion.StrategyVersionId, cancellationToken));
        AddIfPresent(existing, await dbContext.Experiments.AsNoTracking().SingleOrDefaultAsync(
            item => item.ExperimentId == bundle.Experiment.ExperimentId, cancellationToken));
        return existing;
    }

    private bool ExistingMatches(IReadOnlyList<object> existing, ResearchFoundationBundle bundle) =>
        EntityMatches(existing.OfType<ResearchSourceEntity>().Single(), Map(bundle.Source)) &&
        EntityMatches(existing.OfType<ResearchClaimEntity>().Single(), Map(bundle.Claim)) &&
        EntityMatches(existing.OfType<StrategyDefinitionEntity>().Single(), Map(bundle.StrategyDefinition)) &&
        EntityMatches(existing.OfType<StrategyVersionEntity>().Single(), Map(bundle.StrategyVersion)) &&
        EntityMatches(existing.OfType<DatasetDefinitionEntity>().Single(), Map(bundle.DatasetDefinition)) &&
        EntityMatches(existing.OfType<ExperimentEntity>().Single(), Map(bundle.Experiment));

    private bool AttachedExperimentMatches(IReadOnlyList<object> existing, ResearchFoundationBundle bundle) =>
        EntityMatches(existing.OfType<ResearchSourceEntity>().Single(), Map(bundle.Source)) &&
        AttachedClaimMatches(existing.OfType<ResearchClaimEntity>().Single(), bundle.Claim) &&
        EntityMatches(existing.OfType<StrategyDefinitionEntity>().Single(), Map(bundle.StrategyDefinition)) &&
        EntityMatches(existing.OfType<StrategyVersionEntity>().Single(), Map(bundle.StrategyVersion)) &&
        EntityMatches(existing.OfType<ExperimentEntity>().Single(), Map(bundle.Experiment));

    private bool AttachedClaimMatches(ResearchClaimEntity existing, ResearchClaim expected)
    {
        var expectedEntity = Map(expected);
        if (expectedEntity.Status == ResearchClaimStatus.Proposed &&
            existing.Status != ResearchClaimStatus.Proposed)
        {
            expectedEntity.Status = existing.Status;
        }

        return EntityMatches(existing, expectedEntity);
    }

    private static void ValidateAttachmentRelationships(ResearchFoundationBundle bundle)
    {
        if (bundle.DatasetDefinition.SourceId == bundle.Source.SourceId)
        {
            throw new InvalidOperationException(
                "The experiment approval source must be distinct from the accepted dataset provenance source.");
        }

        if (bundle.Claim.SourceId != bundle.Source.SourceId ||
            bundle.StrategyVersion.StrategyDefinitionId != bundle.StrategyDefinition.StrategyDefinitionId ||
            bundle.Experiment.ClaimId != bundle.Claim.ClaimId ||
            bundle.Experiment.StrategyVersionId != bundle.StrategyVersion.StrategyVersionId ||
            bundle.Experiment.DatasetDefinitionId != bundle.DatasetDefinition.DatasetDefinitionId)
        {
            throw new InvalidOperationException("The experiment attachment graph contains inconsistent relationships.");
        }
    }

    private bool EntityMatches<TEntity>(TEntity existing, TEntity expected)
        where TEntity : class
    {
        var entityType = dbContext.Model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"Entity type {typeof(TEntity).Name} is not mapped.");
        foreach (var property in entityType.GetProperties())
        {
            var existingValue = property.PropertyInfo?.GetValue(existing);
            var expectedValue = property.PropertyInfo?.GetValue(expected);
            var matches = property.GetColumnType() == "jsonb" &&
                          existingValue is string existingJson &&
                          expectedValue is string expectedJson
                ? JsonNode.DeepEquals(JsonNode.Parse(existingJson), JsonNode.Parse(expectedJson))
                : Equals(existingValue, expectedValue);
            if (!matches)
            {
                throw new InvalidOperationException(
                    $"Foundation identity exists with different {typeof(TEntity).Name}.{property.Name} content.");
            }
        }

        return true;
    }

    private static void AddIfPresent(List<object> destination, object? value)
    {
        if (value is not null)
        {
            destination.Add(value);
        }
    }

    private static ResearchSourceEntity Map(ResearchSource item) => new()
    {
        SourceId = item.SourceId,
        Name = item.Name,
        SourceType = item.SourceType,
        Reference = item.Reference,
        Revision = item.Revision,
        HashAlgorithm = item.HashAlgorithm,
        ContentHash = item.ContentHash,
        RetrievedAtUtc = item.RetrievedAtUtc
    };

    private static ResearchClaimEntity Map(ResearchClaim item) => new()
    {
        ClaimId = item.ClaimId,
        SourceId = item.SourceId,
        Statement = item.Statement,
        Status = item.Status,
        CreatedAtUtc = item.CreatedAtUtc
    };

    private static StrategyDefinitionEntity Map(StrategyDefinition item) => new()
    {
        StrategyDefinitionId = item.StrategyDefinitionId,
        StrategyCode = item.StrategyCode,
        Description = item.Description,
        CreatedAtUtc = item.CreatedAtUtc
    };

    private static StrategyVersionEntity Map(StrategyVersion item) => new()
    {
        StrategyVersionId = item.StrategyVersionId,
        StrategyDefinitionId = item.StrategyDefinitionId,
        Version = item.Version,
        CanonicalDefinitionJson = item.CanonicalDefinitionJson,
        DefinitionHash = item.DefinitionHash,
        CreatedAtUtc = item.CreatedAtUtc
    };

    private static DatasetDefinitionEntity Map(DatasetDefinition item) => new()
    {
        DatasetDefinitionId = item.DatasetDefinitionId,
        SourceId = item.SourceId,
        Name = item.Name,
        Version = item.Version,
        Symbol = item.Symbol,
        Timeframe = item.Timeframe,
        FromUtc = item.FromUtc,
        ToUtc = item.ToUtc,
        CandleCount = item.CandleCount,
        CanonicalManifestJson = item.CanonicalManifestJson,
        HashAlgorithm = item.HashAlgorithm,
        ContentHash = item.ContentHash,
        CreatedAtUtc = item.CreatedAtUtc
    };

    private static ExperimentEntity Map(Experiment item) => new()
    {
        ExperimentId = item.ExperimentId,
        ClaimId = item.ClaimId,
        StrategyVersionId = item.StrategyVersionId,
        DatasetDefinitionId = item.DatasetDefinitionId,
        Name = item.Name,
        Objective = item.Objective,
        CanonicalParametersJson = item.CanonicalParametersJson,
        CreatedAtUtc = item.CreatedAtUtc
    };

    private static ValidationResultEntity Map(ValidationResult item) => new()
    {
        ValidationResultId = item.ValidationResultId,
        ExperimentId = item.ExperimentId,
        RunId = item.RunId,
        Method = item.Method,
        Decision = item.Decision,
        TrainingFromUtc = item.TrainingFromUtc,
        TrainingToUtc = item.TrainingToUtc,
        ValidationFromUtc = item.ValidationFromUtc,
        ValidationToUtc = item.ValidationToUtc,
        MetricsJson = item.MetricsJson,
        ConfigurationHash = item.ConfigurationHash,
        CreatedAtUtc = item.CreatedAtUtc
    };
}
