using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Data;
using Helix.Application.Abstractions.Handlers;
using Helix.Domain.DriveGroups;
using Helix.Domain.Schedules;
using Helix.Domain.SyncJobs;
using Helix.Domain.Users;

namespace Helix.Application.Features.Schedules.Commands;

public sealed class CreateSchedule(
    IScheduleRepository scheduleRepository,
    IDriveGroupRepository driveGroupRepository,
    ISyncJobRepository syncJobRepository,
    IUnitOfWork unitOfWork,
    ILoggedInUser loggedInUser) : IHandler
{
    public sealed record Request(
        Guid? DriveGroupId,
        ScheduleAction Action,
        TimeOnly TimeOfDay,
        ScheduleDays Days,
        Guid? SyncJobId = null);

    public async Task<Result<Schedule>> Handle(Request request, CancellationToken cancellationToken = default)
    {
        Result validationResult = Validate(request.Action, request.Days, request.SyncJobId);
        if (validationResult.IsFailure)
        {
            return Result.Failure<Schedule>(validationResult.Error);
        }

        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<Schedule>(AuthenticationErrors.InvalidPermissions);
        }

        Result targetResult = await ValidateTargetAsync(
            driveGroupRepository,
            syncJobRepository,
            loggedInUser,
            request.Action,
            request.DriveGroupId,
            request.SyncJobId,
            cancellationToken);

        if (targetResult.IsFailure)
        {
            return Result.Failure<Schedule>(targetResult.Error);
        }

        var schedule = Schedule.Create(
            loggedInUser.UserId,
            request.DriveGroupId,
            request.Action,
            request.TimeOfDay,
            request.Days,
            request.SyncJobId);

        scheduleRepository.Insert(schedule);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return schedule;
    }

    internal static Result Validate(ScheduleAction action, ScheduleDays days, Guid? syncJobId = null)
    {
        if (!Enum.IsDefined(action))
        {
            return Result.Failure(ScheduleErrors.UnknownAction);
        }

        if (action == ScheduleAction.RunSyncJob && syncJobId is null)
        {
            return Result.Failure(ScheduleErrors.SyncJobRequired);
        }

        return (days & ScheduleDays.Everyday) == ScheduleDays.None
            ? Result.Failure(ScheduleErrors.NoDaysSelected)
            : Result.Success();
    }

    internal static async Task<Result> ValidateTargetAsync(
        IDriveGroupRepository driveGroupRepository,
        ISyncJobRepository syncJobRepository,
        ILoggedInUser loggedInUser,
        ScheduleAction action,
        Guid? driveGroupId,
        Guid? syncJobId,
        CancellationToken cancellationToken)
    {
        if (action == ScheduleAction.RunSyncJob)
        {
            Guid jobId = syncJobId!.Value;
            SyncJob? job = await syncJobRepository.GetByIdAsync(jobId, cancellationToken);

            return job is not null && job.UserId == loggedInUser.UserId
                ? Result.Success()
                : Result.Failure(SyncJobErrors.NotFound(jobId));
        }

        if (driveGroupId is Guid groupId &&
            !await IsOwnedGroupAsync(driveGroupRepository, loggedInUser, groupId, cancellationToken))
        {
            return Result.Failure(DriveGroupErrors.NotFound(groupId));
        }

        return Result.Success();
    }

    private static async Task<bool> IsOwnedGroupAsync(
        IDriveGroupRepository driveGroupRepository,
        ILoggedInUser loggedInUser,
        Guid groupId,
        CancellationToken cancellationToken)
    {
        DriveGroup? group = await driveGroupRepository.GetByIdAsNoTrackingAsync(groupId, cancellationToken);

        return group is not null && group.UserId == loggedInUser.UserId;
    }
}
