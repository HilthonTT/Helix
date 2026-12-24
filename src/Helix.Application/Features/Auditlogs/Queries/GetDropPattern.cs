using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Features.Auditlogs.Contracts;
using Helix.Domain.Auditlogs;
using Helix.Domain.Users;

namespace Helix.Application.Features.Auditlogs.Queries;

public sealed class GetDropPattern(
    IAuditlogRepository auditlogRepository,
    ILoggedInUser loggedInUser,
    IDateTimeProvider dateTimeProvider) : IHandler
{
    public const int WindowDays = 84;

    public const int MinimumPeak = 3;

    public sealed record Request(TimeZoneInfo? TimeZone = null);

    public async Task<Result<DropPattern>> Handle(
        Request? request = null,
        CancellationToken cancellationToken = default)
    {
        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<DropPattern>(AuthenticationErrors.InvalidPermissions);
        }

        TimeZoneInfo zone = request?.TimeZone ?? TimeZoneInfo.Local;

        List<Auditlog> history = await auditlogRepository.GetSinceAsNoTrackingAsync(
            loggedInUser.UserId,
            dateTimeProvider.UtcNow.AddDays(-WindowDays),
            cancellationToken);

        List<DropSlot> slots = [.. history
            .Where(row => row.Action == AuditAction.DriveDisconnected)
            .Select(row => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(row.CreatedOnUtc, DateTimeKind.Utc), zone))
            .GroupBy(local => (local.DayOfWeek, local.Hour))
            .Select(group => new DropSlot(group.Key.DayOfWeek, group.Key.Hour, group.Count()))
            .OrderBy(slot => slot.Day)
            .ThenBy(slot => slot.Hour)];

        return new DropPattern(WindowDays, slots, PeakOf(slots));
    }

    private static DropSlot? PeakOf(List<DropSlot> slots)
    {
        if (slots.Count == 0)
        {
            return null;
        }

        int most = slots.Max(slot => slot.Count);
        List<DropSlot> highest = [.. slots.Where(slot => slot.Count == most)];

        return most >= MinimumPeak && highest.Count == 1 ? highest[0] : null;
    }
}
