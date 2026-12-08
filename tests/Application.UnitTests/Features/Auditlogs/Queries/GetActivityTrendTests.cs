using FluentAssertions;
using Helix.Application.Abstractions.Authentication;
using Helix.Application.Features.Auditlogs.Contracts;
using Helix.Application.Features.Auditlogs.Queries;
using Helix.Domain.Auditlogs;
using Helix.Domain.Users;
using NSubstitute;

namespace Application.UnitTests.Features.Auditlogs.Queries;

public sealed class GetActivityTrendTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private static readonly DateTime UtcNow = new(2026, 12, 8, 15, 30, 0, DateTimeKind.Utc);

    private readonly GetActivityTrend _getActivityTrend;

    private readonly IAuditlogRepository _auditlogRepositoryMock;
    private readonly ILoggedInUser _loggedInUserMock;

    public GetActivityTrendTests()
    {
        _auditlogRepositoryMock = Substitute.For<IAuditlogRepository>();
        _loggedInUserMock = Substitute.For<ILoggedInUser>();

        IDateTimeProvider clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(UtcNow);

        _loggedInUserMock.UserId.Returns(UserId);
        _loggedInUserMock.IsLoggedIn.Returns(true);

        _getActivityTrend = new(_auditlogRepositoryMock, _loggedInUserMock, clock);
    }

    private void HaveHistory(params Auditlog[] rows) =>
        _auditlogRepositoryMock
            .GetSinceAsNoTrackingAsync(UserId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns([.. rows]);

    [Fact]
    public async Task Handle_Should_ReturnError_WhenNotSignedIn()
    {
        _loggedInUserMock.IsLoggedIn.Returns(false);

        Result<ActivityTrend> result = await _getActivityTrend.Handle();

        result.Error.Should().Be(AuthenticationErrors.InvalidPermissions);
    }

    [Fact]
    public async Task Handle_Should_ReturnOneBucketPerDay_EndingToday()
    {
        HaveHistory();

        Result<ActivityTrend> result = await _getActivityTrend.Handle(new GetActivityTrend.Request(7, TimeZoneInfo.Utc));

        result.Value.Days.Should().HaveCount(7);
        result.Value.Days[0].Date.Should().Be(new DateOnly(2026, 12, 2));
        result.Value.Days[^1].Date.Should().Be(new DateOnly(2026, 12, 8));
        result.Value.Total.Should().Be(0);
    }

    [Fact]
    public async Task Handle_Should_AskForHistoryFromTheStartOfTheFirstDay()
    {
        HaveHistory();

        await _getActivityTrend.Handle(new GetActivityTrend.Request(7, TimeZoneInfo.Utc));

        await _auditlogRepositoryMock.Received(1).GetSinceAsNoTrackingAsync(
            UserId,
            new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_CountEachActionOnItsDay()
    {
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();

        HaveHistory(
            At(AuditAction.DriveDisconnected, first, UtcNow.AddHours(-1)),
            At(AuditAction.DriveReconnected, first, UtcNow.AddMinutes(-50)),
            At(AuditAction.DriveDisconnected, second, UtcNow.AddDays(-2)),
            At(AuditAction.DriveReconnectFailed, second, UtcNow.AddDays(-2)));

        Result<ActivityTrend> result = await _getActivityTrend.Handle(new GetActivityTrend.Request(7, TimeZoneInfo.Utc));

        ActivityTrend trend = result.Value;

        trend.Total.Should().Be(4);
        trend.Count(AuditAction.DriveDisconnected).Should().Be(2);
        trend.Count(AuditAction.DriveReconnectFailed).Should().Be(1);
        trend.AffectedDrives.Should().Be(2);

        trend.Days[^1].Count(AuditAction.DriveDisconnected).Should().Be(1);
        trend.Days[^1].Count(AuditAction.DriveReconnected).Should().Be(1);
        trend.Days[^3].Total.Should().Be(2);
    }

    [Fact]
    public async Task Handle_Should_IgnoreRowsOutsideTheWindow()
    {
        HaveHistory(At(AuditAction.DriveDisconnected, Guid.NewGuid(), UtcNow.AddDays(-30)));

        Result<ActivityTrend> result = await _getActivityTrend.Handle(new GetActivityTrend.Request(7, TimeZoneInfo.Utc));

        result.Value.Total.Should().Be(0);
        result.Value.AffectedDrives.Should().Be(0);
    }

    [Fact]
    public async Task Handle_Should_ClampTheWindow()
    {
        HaveHistory();

        Result<ActivityTrend> result = await _getActivityTrend.Handle(new GetActivityTrend.Request(0, TimeZoneInfo.Utc));

        result.Value.WindowDays.Should().Be(1);
        result.Value.Days.Should().ContainSingle();
    }

    private static Auditlog At(AuditAction action, Guid driveId, DateTime createdOnUtc)
    {
        Auditlog row = Auditlog.ForDrive(UserId, action, driveId, "Drive", "Z");
        row.CreatedOnUtc = createdOnUtc;

        return row;
    }
}
