using FluentAssertions;
using Helix.Application.Abstractions.NasSystems;
using Helix.Application.Core.NasSystems;

namespace Application.UnitTests.Core.NasSystems;

public class NasHealthTests
{
    private const long Terabyte = 1_000_000_000_000;

    [Fact]
    public void Evaluate_Should_ReportNothing_WhenEverythingIsWithinLimits()
    {
        var status = new NasSystemStatus
        {
            CpuTemperatureCelsius = 50,
            SystemTemperatureCelsius = 40,
            Pools = [new NasPool("Pool 1", "5", NasPoolState.Normal, 10 * Terabyte, 5 * Terabyte, 4)],
            Disks = [Disk("1", NasDiskState.Normal, 38)],
            Fans = [new NasFan("1", 900, false)],
        };

        NasHealth.Evaluate(status).Should().BeEmpty();
    }

    [Theory]
    [InlineData(NasPoolState.Degraded, NasIssueKind.PoolDegraded, NasIssueSeverity.Critical)]
    [InlineData(NasPoolState.Corrupted, NasIssueKind.PoolCorrupted, NasIssueSeverity.Critical)]
    [InlineData(NasPoolState.Warning, NasIssueKind.PoolWarning, NasIssueSeverity.Warning)]
    [InlineData(NasPoolState.Rebuilding, NasIssueKind.PoolRebuilding, NasIssueSeverity.Warning)]
    public void Evaluate_Should_ReportPoolState(NasPoolState state, NasIssueKind kind, NasIssueSeverity severity)
    {
        var status = new NasSystemStatus { Pools = [new NasPool("Main", null, state, 0, 0, null)] };

        NasHealth.Evaluate(status).Should().ContainSingle()
            .Which.Should().Be(new NasIssue(kind, severity, "Main", null));
    }

    [Theory]
    [InlineData(NasPoolState.Normal)]
    [InlineData(NasPoolState.Busy)]
    [InlineData(NasPoolState.Unknown)]
    public void Evaluate_Should_NotReport_PoolsThatAreFineOrUnknown(NasPoolState state)
    {
        var status = new NasSystemStatus { Pools = [new NasPool("Main", null, state, Terabyte, 0, null)] };

        NasHealth.Evaluate(status).Should().BeEmpty();
    }

    [Theory]
    [InlineData(0.89, null)]
    [InlineData(0.92, NasIssueSeverity.Warning)]
    [InlineData(0.98, NasIssueSeverity.Critical)]
    public void Evaluate_Should_ReportNearlyFullPools(double usedShare, NasIssueSeverity? expected)
    {
        var status = new NasSystemStatus
        {
            Pools = [new NasPool("Main", null, NasPoolState.Unknown, 100 * Terabyte, (long)(usedShare * 100 * Terabyte), null)],
        };

        IReadOnlyList<NasIssue> issues = NasHealth.Evaluate(status);

        if (expected is null)
        {
            issues.Should().BeEmpty();
        }
        else
        {
            issues.Should().ContainSingle(issue => issue.Kind == NasIssueKind.PoolNearlyFull)
                .Which.Severity.Should().Be(expected);
        }
    }

    [Theory]
    [InlineData(54.4, null)]
    [InlineData(55, NasIssueSeverity.Warning)]
    [InlineData(62, NasIssueSeverity.Critical)]
    public void Evaluate_Should_ReportHotDisks(double celsius, NasIssueSeverity? expected)
    {
        var status = new NasSystemStatus { Disks = [Disk("2", NasDiskState.Normal, celsius)] };

        IReadOnlyList<NasIssue> issues = NasHealth.Evaluate(status);

        if (expected is null)
        {
            issues.Should().BeEmpty();
        }
        else
        {
            issues.Should().ContainSingle().Which.Should().Be(
                new NasIssue(NasIssueKind.DiskHot, expected.Value, "2", Math.Round(celsius)));
        }
    }

    [Theory]
    [InlineData(NasDiskState.Failure, NasIssueKind.DiskFailing, NasIssueSeverity.Critical)]
    [InlineData(NasDiskState.Critical, NasIssueKind.DiskFailing, NasIssueSeverity.Critical)]
    [InlineData(NasDiskState.Warning, NasIssueKind.DiskWarning, NasIssueSeverity.Warning)]
    public void Evaluate_Should_ReportDiskState(NasDiskState state, NasIssueKind kind, NasIssueSeverity severity)
    {
        var status = new NasSystemStatus { Disks = [Disk("3", state, null)] };

        NasHealth.Evaluate(status).Should().ContainSingle()
            .Which.Should().Be(new NasIssue(kind, severity, "3", null));
    }

    [Fact]
    public void Evaluate_Should_ReportFanAlerts_AndHotCpu()
    {
        var status = new NasSystemStatus
        {
            CpuTemperatureCelsius = 96,
            Fans = [new NasFan("1", 0, true), new NasFan("2", 1200, false)],
        };

        IReadOnlyList<NasIssue> issues = NasHealth.Evaluate(status);

        issues.Should().HaveCount(2);
        issues[0].Should().Be(new NasIssue(NasIssueKind.CpuHot, NasIssueSeverity.Critical, string.Empty, 96));
        issues[1].Should().Be(new NasIssue(NasIssueKind.FanAlert, NasIssueSeverity.Warning, "1", 0));
    }

    [Fact]
    public void Evaluate_Should_PutCriticalIssuesFirst()
    {
        var status = new NasSystemStatus
        {
            Pools = [new NasPool("Main", null, NasPoolState.Warning, 0, 0, null)],
            Disks = [Disk("1", NasDiskState.Failure, null)],
        };

        NasHealth.Evaluate(status).Select(issue => issue.Kind).Should()
            .Equal(NasIssueKind.DiskFailing, NasIssueKind.PoolWarning);
    }

    [Fact]
    public void Key_Should_TellTheSameIssueOnDifferentSubjectsApart()
    {
        new NasIssue(NasIssueKind.DiskHot, NasIssueSeverity.Warning, "1", 56).Key.Should()
            .Be(new NasIssue(NasIssueKind.DiskHot, NasIssueSeverity.Critical, "1", 63).Key)
            .And.NotBe(new NasIssue(NasIssueKind.DiskHot, NasIssueSeverity.Warning, "2", 56).Key);
    }

    private static NasDisk Disk(string slot, NasDiskState state, double? celsius) =>
        new(slot, "Model", "Serial", NasDiskKind.Hdd, 4 * Terabyte, state, celsius, 1000, false);
}
