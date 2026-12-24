using FluentAssertions;
using Helix.Application.Abstractions.Authentication;
using Helix.Application.Features.Auditlogs.Contracts;
using Helix.Application.Features.Auditlogs.Queries;
using Helix.Domain.Auditlogs;
using Helix.Domain.Users;
using NSubstitute;

namespace Application.UnitTests.Features.Auditlogs.Queries;

public sealed class GetDropPatternTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private static readonly DateTime UtcNow = new(2026, 12, 8, 15, 30, 0, DateTimeKind.Utc);

    private static readonly DateTime TuesdayNight = new(2026, 12, 8, 3, 10, 0, DateTimeKind.Utc);

    private static readonly GetDropPattern.Request Utc = new(TimeZoneInfo.Utc);

    private readonly GetDropPattern _getDropPattern;

    private readonly IAuditlogRepository _auditlogRepositoryMock;
    private readonly ILoggedInUser _loggedInUserMock;

    public GetDropPatternTests()
    {
        _auditlogRepositoryMock = Substitute.For<IAuditlogRepository>();
        _loggedInUserMock = Substitute.For<ILoggedInUser>();

        IDateTimeProvider clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(UtcNow);

        _loggedInUserMock.UserId.Returns(UserId);
        _loggedInUserMock.IsLoggedIn.Returns(true);

        _getDropPattern = new(_auditlogRepositoryMock, _loggedInUserMock, clock);
    }

    [Fact]
    public async Task Handle_Should_ReturnError_WhenNotSignedIn()
    {
        _loggedInUserMock.IsLoggedIn.Returns(false);

        Result<DropPattern> result = await _getDropPattern.Handle();

        result.Error.Should().Be(AuthenticationErrors.InvalidPermissions);
    }

    [Fact]
    public async Task Handle_Should_ReadWholeWeeks()
    {
        HaveHistory();

        Result<DropPattern> result = await _getDropPattern.Handle(Utc);

        (GetDropPattern.WindowDays % 7).Should().Be(0);
        result.Value.WindowDays.Should().Be(GetDropPattern.WindowDays);
        result.Value.Total.Should().Be(0);
        result.Value.Peak.Should().BeNull();

        await _auditlogRepositoryMock.Received(1).GetSinceAsNoTrackingAsync(
            UserId,
            UtcNow.AddDays(-GetDropPattern.WindowDays),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_AddUpTheSameHourOfTheSameWeekday()
    {
        HaveHistory(
            At(AuditAction.DriveDisconnected, TuesdayNight),
            At(AuditAction.DriveDisconnected, TuesdayNight.AddDays(-7).AddMinutes(40)),
            At(AuditAction.DriveDisconnected, TuesdayNight.AddDays(-14)),
            At(AuditAction.DriveDisconnected, TuesdayNight.AddDays(-1)));

        Result<DropPattern> result = await _getDropPattern.Handle(Utc);

        result.Value.Count(DayOfWeek.Tuesday, 3).Should().Be(3);
        result.Value.Count(DayOfWeek.Monday, 3).Should().Be(1);
        result.Value.Count(DayOfWeek.Tuesday, 4).Should().Be(0);
        result.Value.Total.Should().Be(4);
        result.Value.Peak.Should().Be(new DropSlot(DayOfWeek.Tuesday, 3, 3));
    }

    [Fact]
    public async Task Handle_Should_CountOnlyDrops()
    {
        HaveHistory(
            At(AuditAction.DriveReconnected, TuesdayNight),
            At(AuditAction.DriveReconnectFailed, TuesdayNight),
            At(AuditAction.DriveUpdated, TuesdayNight),
            At(AuditAction.Legacy, TuesdayNight));

        Result<DropPattern> result = await _getDropPattern.Handle(Utc);

        result.Value.Slots.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_Should_UseTheLocalDayAndHour()
    {
        TimeZoneInfo zone = TimeZoneInfo.CreateCustomTimeZone("West", TimeSpan.FromHours(-5), "West", "West");

        HaveHistory(At(AuditAction.DriveDisconnected, TuesdayNight));

        Result<DropPattern> result = await _getDropPattern.Handle(new GetDropPattern.Request(zone));

        result.Value.Slots.Should().Equal(new DropSlot(DayOfWeek.Monday, 22, 1));
    }

    [Fact]
    public async Task Handle_Should_NameNoPeak_WhenDropsAreFewOrTied()
    {
        HaveHistory(
            At(AuditAction.DriveDisconnected, TuesdayNight),
            At(AuditAction.DriveDisconnected, TuesdayNight.AddDays(-7)));

        (await _getDropPattern.Handle(Utc)).Value.Peak.Should().BeNull();

        HaveHistory([.. Enumerable.Range(0, GetDropPattern.MinimumPeak).SelectMany(week => new[]
        {
            At(AuditAction.DriveDisconnected, TuesdayNight.AddDays(-7 * week)),
            At(AuditAction.DriveDisconnected, TuesdayNight.AddDays(-7 * week - 1)),
        })]);

        (await _getDropPattern.Handle(Utc)).Value.Peak.Should().BeNull();
    }

    private void HaveHistory(params Auditlog[] rows) =>
        _auditlogRepositoryMock
            .GetSinceAsNoTrackingAsync(UserId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns([.. rows]);

    private static Auditlog At(AuditAction action, DateTime createdOnUtc)
    {
        Auditlog row = Auditlog.ForDrive(UserId, action, Guid.NewGuid(), "Drive", "Z");
        row.CreatedOnUtc = createdOnUtc;

        return row;
    }
}
