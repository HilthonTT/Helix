using FluentAssertions;
using Helix.Infrastructure.Diagnostics;
using SharedKernel.Results;
using System.Globalization;

namespace Infrastructure.UnitTests.Diagnostics;

public sealed class DiagnosticsFileNameTests : IDisposable
{
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;

    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        $"helix-name-tests-{Guid.CreateVersion7():N}");

    [Fact]
    public async Task FileNames_Should_UseTheGregorianYear_UnderABuddhistCalendar()
    {
        CultureInfo.CurrentCulture = new CultureInfo("th-TH");

        string year = DateTime.UtcNow.Year.ToString(CultureInfo.InvariantCulture);
        string export = Path.Combine(_directory, "export");
        Directory.CreateDirectory(export);

        using var writer = new LogFileWriter(() => _directory, retainedDays: 14);
        writer.Write("hello");

        Result<string> exported = await new DiagnosticsLog(writer).ExportAsync(export);

        Path.GetFileName(writer.GetFiles().Single()).Should().StartWith($"helix-{year}");
        Path.GetFileName(exported.Value).Should().StartWith($"helix-diagnostics-{year}");
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _culture;
        Directory.Delete(_directory, recursive: true);
    }
}
