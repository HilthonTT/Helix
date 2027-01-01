using FluentAssertions;
using Helix.Infrastructure.Desktop;

namespace Infrastructure.UnitTests.Desktop;

public class FileBrowserTests
{
    [Theory]
    [InlineData(@"Z:\", @"Z:\")]
    [InlineData("Z:", @"Z:\")]
    [InlineData(@"Z:\media\setup", @"Z:\media\setup\")]
    [InlineData(@"Z:\media\setup\", @"Z:\media\setup\")]
    public void FolderStart_Should_NameAFolder_NeverAProgramBesideIt(string path, string expected)
    {
        FileBrowser.FolderStart(path).FileName.Should().Be(expected);
    }
}
