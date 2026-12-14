using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Data;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Core.Schedules;
using Helix.Application.Features.Schedules.Contracts;
using Helix.Domain.DriveGroups;
using Helix.Domain.Drives;
using Helix.Domain.Schedules;
using Helix.Domain.SyncJobs;
using Helix.Domain.Users;

namespace Helix.Application.Features.Schedules.Commands;

public sealed class RunSchedule(
    IScheduleRepository scheduleRepository,
    IDriveGroupRepository driveGroupRepository,
    IDriveRepository driveRepository,
    ISyncJobRepository syncJobRepository,
    IUnitOfWork unitOfWork,
    ILoggedInUser loggedInUser,
    INasConnector nasConnector,
    IDriveMonitor driveMonitor,
    INetworkLocation networkLocation,
    IDateTimeProvider dateTimeProvider) : IHandler
{
    public sealed record Request(Guid ScheduleId);

    public async Task<Result<ScheduleRun>> Handle(Request request, CancellationToken cancellationToken = default)
    {
        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<ScheduleRun>(AuthenticationErrors.InvalidPermissions);
        }

        Schedule? schedule = await scheduleRepository.GetByIdAsync(request.ScheduleId, cancellationToken);
        if (schedule is null)
        {
            return Result.Failure<ScheduleRun>(ScheduleErrors.NotFound(request.ScheduleId));
        }

        if (schedule.UserId != loggedInUser.UserId)
        {
            return Result.Failure<ScheduleRun>(AuthenticationErrors.InvalidPermissions);
        }

        List<Drive> drives = await driveRepository.GetAsync(loggedInUser.UserId, cancellationToken);

        Dictionary<Guid, DriveGroup> groups = schedule.DriveGroupId is not null
            ? (await driveGroupRepository.GetAsNoTrackingAsync(loggedInUser.UserId, cancellationToken))
                .ToDictionary(group => group.Id)
            : [];

        Dictionary<Guid, SyncJob> syncJobs = schedule.RunsSyncJob
            ? (await syncJobRepository.GetAsNoTrackingAsync(loggedInUser.UserId, cancellationToken))
                .ToDictionary(job => job.Id)
            : [];

        var runner = new ScheduleRunner(nasConnector, driveMonitor, networkLocation, unitOfWork, dateTimeProvider);

        return await runner.RunAsync(schedule, drives, groups, syncJobs, cancellationToken);
    }
}
