using System.Text.RegularExpressions;
using FluentAssertions;

namespace ArchitectureTests.Presentation;

public sealed class ThemeArtTests
{
    private static readonly string[] Images = ["helix_logo", "brand_background", "brand_helix"];

    [Fact]
    public void EveryPaletteWithItsOwnArt_Should_HaveAllItsImages()
    {
        string app = Path.Combine(RepositoryRoot(), "src", "Helix.App");
        string palettes = File.ReadAllText(Path.Combine(app, "Theming", "ThemePalettes.cs"));

        List<string> arts = [.. Regex.Matches(palettes, "Art: \"([a-z]+)\"").Select(match => match.Groups[1].Value)];

        List<string> missing = [.. arts
            .SelectMany(art => Images.Select(image => $"{image}_{art}.svg"))
            .Concat(Images.Select(image => $"{image}.svg"))
            .Where(file => !File.Exists(Path.Combine(app, "Resources", "Images", file)))];

        arts.Should().NotBeEmpty();
        missing.Should().BeEmpty("a missing image leaves an empty space where the logo belongs; run docs/brand/generate.py");
    }

    [Fact]
    public void Views_Should_TakeBrandImagesFromTheTheme()
    {
        string app = Path.Combine(RepositoryRoot(), "src", "Helix.App");

        List<string> offenders = [.. Directory
            .EnumerateFiles(app, "*.xaml", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(app, path))
            .Where(path => !path.StartsWith("obj", StringComparison.Ordinal) && !path.StartsWith("bin", StringComparison.Ordinal))
            .Where(path => Images.Any(image => File.ReadAllText(Path.Combine(app, path)).Contains($"{image}.png", StringComparison.Ordinal)))];

        offenders.Should().BeEmpty("an image named directly keeps its color when the theme changes");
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
