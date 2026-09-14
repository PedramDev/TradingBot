using System.Text.Json;

namespace TradingBot.CoreE2E;

public sealed class CoreE2EApplication(IResearchDatasetReader reader)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
    };

    public async Task<int> ExecuteAsync(
        string? connectionString,
        TextWriter output,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            await output.WriteLineAsync("CORE_E2E_BLOCKED: ConnectionStrings__TradingBotDb is not configured.");
            return 2;
        }

        try
        {
            var manifest = CoreE2EManifest.CreateApproved();
            var dataset = await reader.ReadAsync(connectionString, manifest, cancellationToken);
            var verification = new CoreE2EVerifier().Verify(dataset.Candles, manifest);
            var report = CoreE2EOutput.Create(verification, manifest);
            var json = JsonSerializer.Serialize(report, JsonOptions);
            await output.WriteLineAsync(json);
            return report.Verdict == "CORE_E2E_PASS" ? 0 : 1;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            var blocked = JsonSerializer.Serialize(new
            {
                Verdict = "CORE_E2E_BLOCKED",
                ErrorType = exception.GetType().Name,
                exception.Message,
            }, JsonOptions);
            await output.WriteLineAsync(blocked);
            return 2;
        }
    }
}
