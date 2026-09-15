using Research.Domain.Foundation;

namespace Research.Contracts;

public sealed record ResearchFoundationBundle(
    ResearchSource Source,
    ResearchClaim Claim,
    StrategyDefinition StrategyDefinition,
    StrategyVersion StrategyVersion,
    DatasetDefinition DatasetDefinition,
    Experiment Experiment);

public interface IResearchCatalogRepository
{
    Task SaveFoundationAsync(ResearchFoundationBundle bundle, CancellationToken cancellationToken);
    Task AttachExperimentToAcceptedDatasetAsync(
        ResearchFoundationBundle bundle,
        CancellationToken cancellationToken);
    Task SetClaimStatusAsync(
        Guid claimId,
        ResearchClaimStatus expectedStatus,
        ResearchClaimStatus finalStatus,
        CancellationToken cancellationToken);
    Task SaveValidationAsync(ValidationResult validationResult, CancellationToken cancellationToken);
}
