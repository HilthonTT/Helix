using FluentAssertions;

namespace ArchitectureTests.Presentation;

public sealed class ConfirmationTests
{
    [Fact]
    public void Questions_Should_GoThroughConfirmation_SoTheIdleLockIsRespected()
    {
        string app = Path.Combine(RepositoryRoot(), "src", "Helix.App");

        List<string> offenders = [.. Directory
            .EnumerateFiles(app, "*.cs", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(app, path))
            .Where(path => !path.StartsWith("obj", StringComparison.Ordinal) && !path.StartsWith("bin", StringComparison.Ordinal))
            .Where(path => path != Path.Combine("Common", "Confirmation.cs"))
            .Where(path => File.ReadAllText(Path.Combine(app, path)).Contains(".DisplayAlert", StringComparison.Ordinal))];

        offenders.Should().BeEmpty("a question asked elsewhere can be answered from behind the idle lock");
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Helix.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Helix.slnx was not found above the test output.");
    }
}
