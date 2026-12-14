using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Data;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Abstractions.Time;
using Helix.Application.Core.Schedules;
using Helix.Application.Features.Schedules.Contracts;
using Helix.Domain.DriveGroups;
using Helix.Domain.Drives;
using Helix.Domain.Schedules;
using Helix.Domain.SyncJobs;
using Helix.Domain.Users;

namespace Helix.Application.Features.Schedules.Commands;

public sealed class RunDueSchedules(
    IScheduleRepository scheduleRepository,
    IDriveGroupRepository driveGroupRepository,
    IDriveRepository driveRepository,
    ISyncJobRepository syncJobRepository,
    IUnitOfWork unitOfWork,
    ILoggedInUser loggedInUser,
    INasConnector nasConnector,
    IDriveMonitor driveMonitor,
    INetworkLocation networkLocation,
    IDateTimeProvider dateTimeProvider,
    ILocalTimeZone localTimeZone) : IHandler
{
    public static readonly TimeSpan Grace = TimeSpan.FromMinutes(10);

    public async Task<Result<List<ScheduleRun>>> Handle(CancellationToken cancellationToken = default)
    {
        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<List<ScheduleRun>>(AuthenticationErrors.InvalidPermissions);
        }

        List<Schedule> schedules = await scheduleRepository.GetAsync(loggedInUser.UserId, cancellationToken);

        DateTime utcNow = dateTimeProvider.UtcNow;
        TimeZoneInfo zone = localTimeZone.Current;

        List<(Schedule Schedule, DateTime Occurrence)> due = [];

        foreach (Schedule schedule in schedules)
        {
            if (schedule.DueOccurrence(utcNow, zone, Grace) is DateTime occurrence)
            {
                due.Add((schedule, occurrence));
            }
        }

        if (due.Count == 0)
        {
            return new List<ScheduleRun>();
        }

        due = [.. due
            .OrderBy(entry => entry.Occurrence)
            .ThenBy(entry => entry.Schedule.CreatedOnUtc)
            .ThenBy(entry => entry.Schedule.Id)];

        foreach ((Schedule schedule, DateTime occurrence) in due)
        {
            schedule.MarkRun(occurrence);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        List<Drive> drives = await driveRepository.GetAsync(loggedInUser.UserId, cancellationToken);

        Dictionary<Guid, DriveGroup> groups = due.Any(pair => pair.Schedule.DriveGroupId is not null)
            ? (await driveGroupRepository.GetAsNoTrackingAsync(loggedInUser.UserId, cancellationToken))
                .ToDictionary(group => group.Id)
            : [];

        Dictionary<Guid, SyncJob> syncJobs = due.Any(pair => pair.Schedule.RunsSyncJob)
            ? (await syncJobRepository.GetAsNoTrackingAsync(loggedInUser.UserId, cancellationToken))
                .ToDictionary(job => job.Id)
            : [];

        var runner = new ScheduleRunner(nasConnector, driveMonitor, networkLocation, unitOfWork, dateTimeProvider);

        List<ScheduleRun> runs = [];

        foreach ((Schedule schedule, _) in due)
        {
            runs.Add(await runner.RunAsync(schedule, drives, groups, syncJobs, cancellationToken));
        }

        return runs;
    }
}
