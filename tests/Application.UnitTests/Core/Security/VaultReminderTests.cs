using FluentAssertions;
using Helix.Application.Core.Security;

namespace Application.UnitTests.Core.Security;

public class VaultReminderTests
{
    private static readonly DateTime Now = new(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(null, null, 3, true)]
    [InlineData(null, null, 0, false)]
    [InlineData(89, null, 3, false)]
    [InlineData(90, null, 3, true)]
    [InlineData(null, 29, 3, false)]
    [InlineData(200, 30, 3, true)]
    public void IsDue_Should_WaitForAnOldExport_AndAQuietPeriod(int? exportedDaysAgo, int? remindedDaysAgo, int drives, bool expected)
    {
        DateTime? exported = exportedDaysAgo is int e ? Now.AddDays(-e) : null;
        DateTime? reminded = remindedDaysAgo is int r ? Now.AddDays(-r) : null;

        VaultReminder.IsDue(Now, exported, reminded, drives).Should().Be(expected);
    }
}
