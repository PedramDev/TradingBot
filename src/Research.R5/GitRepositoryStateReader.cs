using System.Diagnostics;

namespace Research.R5;

public sealed record GitRepositoryState(string RepositoryRoot, string CommitSha, bool IsDirty);

public static class GitRepositoryStateReader
{
    public static GitRepositoryState ReadSourceCheckout(string startDirectory, string repositoryMarker)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(startDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryMarker);
        var directory = new DirectoryInfo(Path.GetFullPath(startDirectory));
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, repositoryMarker)))
            {
                var state = Read(directory.FullName);
                if (Path.GetFullPath(state.RepositoryRoot) == directory.FullName)
                {
                    return state;
                }
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("The R5 source checkout could not be established from the executable location.");
    }

    public static GitRepositoryState Read(string startDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(startDirectory);
        var fullStartDirectory = Path.GetFullPath(startDirectory);
        if (!Directory.Exists(fullStartDirectory))
        {
            throw new DirectoryNotFoundException(fullStartDirectory);
        }

        var repositoryRoot = RunGit(fullStartDirectory, "rev-parse", "--show-toplevel").Trim();
        if (string.IsNullOrWhiteSpace(repositoryRoot) || !Directory.Exists(repositoryRoot))
        {
            throw new InvalidOperationException("Git did not return a valid repository root.");
        }

        var commitSha = RunGit(repositoryRoot, "rev-parse", "HEAD").Trim().ToLowerInvariant();
        if (commitSha.Length != 40 || commitSha.Any(character => !char.IsAsciiHexDigit(character)))
        {
            throw new InvalidOperationException("Git HEAD is not a 40-character hexadecimal commit SHA.");
        }

        var status = RunGit(repositoryRoot, "status", "--porcelain=v1", "--untracked-files=normal");
        return new GitRepositoryState(repositoryRoot, commitSha, !string.IsNullOrWhiteSpace(status));
    }

    private static string RunGit(string workingDirectory, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("git")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start git to establish report provenance.");
        var standardOutput = process.StandardOutput.ReadToEndAsync();
        var standardError = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        var output = standardOutput.GetAwaiter().GetResult();
        var error = standardError.GetAwaiter().GetResult();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Git provenance command failed with exit code {process.ExitCode}: {error.Trim()}");
        }

        return output;
    }
}
