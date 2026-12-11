using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Features.Auditlogs.Contracts;
using Helix.Domain.Auditlogs;
using Helix.Domain.Users;

namespace Helix.Application.Features.Auditlogs.Queries;

public sealed class GetActivityTrend(
    IAuditlogRepository auditlogRepository,
    ILoggedInUser loggedInUser,
    IDateTimeProvider dateTimeProvider) : IHandler
{
    public const int DefaultDays = 14;

    public const int MaximumDays = 365;

    public sealed record Request(int Days = DefaultDays, TimeZoneInfo? TimeZone = null);

    public async Task<Result<ActivityTrend>> Handle(
        Request? request = null,
        CancellationToken cancellationToken = default)
    {
        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<ActivityTrend>(AuthenticationErrors.InvalidPermissions);
        }

        request ??= new Request();

        int days = Math.Clamp(request.Days, 1, MaximumDays);
        TimeZoneInfo zone = request.TimeZone ?? TimeZoneInfo.Local;

        DateTime utcNow = DateTime.SpecifyKind(dateTimeProvider.UtcNow, DateTimeKind.Utc);
        DateOnly today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utcNow, zone));
        DateOnly firstDay = today.AddDays(1 - days);

        DateTime sinceUtc = StartOfDayUtc(firstDay, zone);

        List<Auditlog> history = await auditlogRepository.GetSinceAsNoTrackingAsync(
            loggedInUser.UserId,
            sinceUtc,
            cancellationToken);

        Dictionary<DateOnly, Dictionary<AuditAction, int>> byDay = [];
        Dictionary<AuditAction, int> totals = [];
        HashSet<Guid> drives = [];

        foreach (Auditlog row in history)
        {
            if (row.Action == AuditAction.Legacy)
            {
                continue;
            }

            DateTime createdUtc = DateTime.SpecifyKind(row.CreatedOnUtc, DateTimeKind.Utc);
            DateOnly day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(createdUtc, zone));

            if (day < firstDay || day > today)
            {
                continue;
            }

            if (!byDay.TryGetValue(day, out Dictionary<AuditAction, int>? counts))
            {
                counts = [];
                byDay[day] = counts;
            }

            counts[row.Action] = counts.GetValueOrDefault(row.Action) + 1;
            totals[row.Action] = totals.GetValueOrDefault(row.Action) + 1;

            if (row.EntityId is Guid driveId)
            {
                drives.Add(driveId);
            }
        }

        List<ActivityDay> series = [.. Enumerable.Range(0, days)
            .Select(offset => firstDay.AddDays(offset))
            .Select(day => new ActivityDay(
                day,
                byDay.TryGetValue(day, out Dictionary<AuditAction, int>? counts)
                    ? counts
                    : new Dictionary<AuditAction, int>()))];

        return new ActivityTrend(days, series, totals, drives.Count);
    }

    private static DateTime StartOfDayUtc(DateOnly day, TimeZoneInfo zone)
    {
        DateTime local = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);

        while (zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(1);
        }

        if (zone.IsAmbiguousTime(local))
        {
            TimeSpan offset = zone.GetAmbiguousTimeOffsets(local).Max();

            return DateTime.SpecifyKind(local - offset, DateTimeKind.Utc);
        }

        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }
}
