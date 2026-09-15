using System.Text;

namespace Research.R5;

public sealed record R5ReportArtifactPaths(
    string JsonPath,
    string MarkdownPath,
    string BackupJsonPath,
    string BackupMarkdownPath,
    bool JsonExisted,
    bool MarkdownExisted);

public static class R5ReportArtifactWriter
{
    public static async Task<R5ReportArtifactPaths> WriteAsync(
        string outputDirectory,
        string jsonContent,
        string markdownContent,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        ArgumentNullException.ThrowIfNull(jsonContent);
        ArgumentNullException.ThrowIfNull(markdownContent);

        var fullDirectory = Path.GetFullPath(outputDirectory);
        Directory.CreateDirectory(fullDirectory);
        var jsonPath = Path.Combine(fullDirectory, "r5-first-experiment-report.json");
        var markdownPath = Path.Combine(fullDirectory, "r5-first-experiment-report.md");
        var operationId = Guid.NewGuid().ToString("N");
        var temporaryJsonPath = jsonPath + ".tmp-" + operationId;
        var temporaryMarkdownPath = markdownPath + ".tmp-" + operationId;
        var backupJsonPath = jsonPath + ".bak-" + operationId;
        var backupMarkdownPath = markdownPath + ".bak-" + operationId;
        var jsonExisted = File.Exists(jsonPath);
        var markdownExisted = File.Exists(markdownPath);

        try
        {
            await File.WriteAllTextAsync(temporaryJsonPath, jsonContent, new UTF8Encoding(false), cancellationToken);
            await File.WriteAllTextAsync(temporaryMarkdownPath, markdownContent, new UTF8Encoding(false), cancellationToken);
            if (jsonExisted) File.Copy(jsonPath, backupJsonPath, overwrite: false);
            if (markdownExisted) File.Copy(markdownPath, backupMarkdownPath, overwrite: false);

            File.Move(temporaryJsonPath, jsonPath, overwrite: true);
            File.Move(temporaryMarkdownPath, markdownPath, overwrite: true);
            return new R5ReportArtifactPaths(
                jsonPath,
                markdownPath,
                backupJsonPath,
                backupMarkdownPath,
                jsonExisted,
                markdownExisted);
        }
        catch
        {
            Restore(jsonPath, backupJsonPath, jsonExisted);
            Restore(markdownPath, backupMarkdownPath, markdownExisted);
            DeleteIfPresent(backupJsonPath);
            DeleteIfPresent(backupMarkdownPath);
            throw;
        }
        finally
        {
            DeleteIfPresent(temporaryJsonPath);
            DeleteIfPresent(temporaryMarkdownPath);
        }
    }

    public static bool Commit(R5ReportArtifactPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return TryDeleteIfPresent(paths.BackupJsonPath) &
               TryDeleteIfPresent(paths.BackupMarkdownPath);
    }

    public static void Delete(R5ReportArtifactPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        Restore(paths.JsonPath, paths.BackupJsonPath, paths.JsonExisted);
        Restore(paths.MarkdownPath, paths.BackupMarkdownPath, paths.MarkdownExisted);
        DeleteIfPresent(paths.BackupJsonPath);
        DeleteIfPresent(paths.BackupMarkdownPath);
    }

    private static void Restore(string finalPath, string backupPath, bool existed)
    {
        if (File.Exists(backupPath))
        {
            File.Move(backupPath, finalPath, overwrite: true);
        }
        else if (!existed)
        {
            DeleteIfPresent(finalPath);
        }
    }

    private static void DeleteIfPresent(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }

    private static bool TryDeleteIfPresent(string path)
    {
        try
        {
            DeleteIfPresent(path);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
