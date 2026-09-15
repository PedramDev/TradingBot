using System.Diagnostics;
using Research.R5;

namespace Research.R5.Tests;

public sealed class GitRepositoryStateReaderTests
{
    [Fact]
    public async Task ReportArtifactWriter_WritesBothRequestedReports()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"research-r5-report-{Guid.NewGuid():N}");
        try
        {
            var paths = await R5ReportArtifactWriter.WriteAsync(directory, "{\"status\":\"complete\"}\n", "# Complete\n");

            Assert.Equal("{\"status\":\"complete\"}\n", await File.ReadAllTextAsync(paths.JsonPath));
            Assert.Equal("# Complete\n", await File.ReadAllTextAsync(paths.MarkdownPath));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ReportArtifactWriter_WhenLaterPersistenceFails_RestoresPreviousReports()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"research-r5-report-{Guid.NewGuid():N}");
        try
        {
            await R5ReportArtifactWriter.WriteAsync(directory, "{\"run\":1}\n", "# Run 1\n");
            var replacement = await R5ReportArtifactWriter.WriteAsync(
                directory, "{\"run\":2}\n", "# Run 2\n");

            R5ReportArtifactWriter.Delete(replacement);

            Assert.Equal("{\"run\":1}\n", await File.ReadAllTextAsync(replacement.JsonPath));
            Assert.Equal("# Run 1\n", await File.ReadAllTextAsync(replacement.MarkdownPath));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ReportArtifactWriter_WhenBackupCleanupIsTemporarilyBlocked_DoesNotThrow()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"research-r5-report-{Guid.NewGuid():N}");
        try
        {
            await R5ReportArtifactWriter.WriteAsync(directory, "{\"run\":1}\n", "# Run 1\n");
            var replacement = await R5ReportArtifactWriter.WriteAsync(
                directory, "{\"run\":2}\n", "# Run 2\n");
            using var lockedBackup = new FileStream(
                replacement.BackupJsonPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.None);

            var cleanupCompleted = R5ReportArtifactWriter.Commit(replacement);

            Assert.False(cleanupCompleted);
            Assert.Equal("{\"run\":2}\n", await File.ReadAllTextAsync(replacement.JsonPath));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ReadSourceCheckout_FindsRepositoryByProjectMarkerInsteadOfCurrentDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"research-r5-source-{Guid.NewGuid():N}");
        var nestedOutput = Path.Combine(directory, "src", "Research.R5", "bin", "Release", "net10.0");
        Directory.CreateDirectory(nestedOutput);
        try
        {
            RunGit(directory, "init");
            RunGit(directory, "config", "user.name", "Test User");
            RunGit(directory, "config", "user.email", "test@example.invalid");
            File.WriteAllText(Path.Combine(directory, "source.marker"), "marker");
            RunGit(directory, "add", "source.marker");
            RunGit(directory, "commit", "-m", "initial");

            var state = GitRepositoryStateReader.ReadSourceCheckout(nestedOutput, "source.marker");

            Assert.Equal(Path.GetFullPath(directory), Path.GetFullPath(state.RepositoryRoot));
            Assert.Equal(RunGit(directory, "rev-parse", "HEAD").Trim(), state.CommitSha);
            Assert.False(state.IsDirty);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Read_UsesRepositoryHeadAndWorkingTreeStatus()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"research-r5-git-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            RunGit(directory, "init");
            RunGit(directory, "config", "user.name", "Research Test");
            RunGit(directory, "config", "user.email", "research-test@example.invalid");
            File.WriteAllText(Path.Combine(directory, "tracked.txt"), "v1");
            RunGit(directory, "add", "tracked.txt");
            RunGit(directory, "commit", "-m", "fixture");
            var expectedCommit = RunGit(directory, "rev-parse", "HEAD").Trim();

            var clean = GitRepositoryStateReader.Read(directory);
            File.WriteAllText(Path.Combine(directory, "untracked.txt"), "pending");
            var dirty = GitRepositoryStateReader.Read(directory);

            Assert.Equal(expectedCommit, clean.CommitSha);
            Assert.False(clean.IsDirty);
            Assert.Equal(expectedCommit, dirty.CommitSha);
            Assert.True(dirty.IsDirty);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    private static void DeleteDirectory(string directory)
    {
        if (!Directory.Exists(directory)) return;
        foreach (var path in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }

        Directory.Delete(directory, recursive: true);
    }

    private static string RunGit(string directory, params string[] arguments)
    {
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start git.");
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0) throw new InvalidOperationException(error);
        return output;
    }
}
