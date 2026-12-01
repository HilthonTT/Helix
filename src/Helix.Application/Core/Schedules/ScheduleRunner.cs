using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Data;
using Helix.Application.Abstractions.Time;
using Helix.Application.Core.Drives;
using Helix.Application.Features.Schedules.Contracts;
using Helix.Domain.DriveGroups;
using Helix.Domain.Drives;
using Helix.Domain.Schedules;

namespace Helix.Application.Core.Schedules;

internal sealed class ScheduleRunner(
    INasConnector nasConnector,
    IDriveMonitor driveMonitor,
    INetworkLocation networkLocation,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider)
{
    private NetworkLocation? _here;

    private bool _locationRead;

    public async Task<ScheduleRun> RunAsync(
        Schedule schedule,
        IReadOnlyList<Drive> drives,
        IReadOnlyDictionary<Guid, DriveGroup> groups,
        CancellationToken cancellationToken)
    {
        DriveGroup? group = null;

        if (schedule.DriveGroupId is Guid groupId && !groups.TryGetValue(groupId, out group))
        {
            return new ScheduleRun(
                schedule.Id,
                schedule.Action,
                null,
                [],
                Result.Failure(DriveGroupErrors.NotFound(groupId)));
        }

        List<Drive> members = group is null
            ? [.. drives]
            : [.. drives.Where(drive => group.DriveIds.Contains(drive.Id))];

        if (group is not null && members.Count == 0)
        {
            return new ScheduleRun(
                schedule.Id,
                schedule.Action,
                group.Name,
                [],
                Result.Failure(DriveGroupErrors.NoMembers(group.Name)));
        }

        if (!schedule.Disconnects && members.Any(IsPinnedWithoutAwayAddress))
        {
            if (!_locationRead)
            {
                _here = await networkLocation.GetCurrentAsync(cancellationToken);
                _locationRead = true;
            }

            members = [.. members.Where(drive => drive.RemoteHost is not null || !drive.IsAwayFrom(_here?.Id))];
        }

        Result outcome = await DriveMountBatch.RunAsync(
            members,
            schedule.Disconnects,
            nasConnector,
            driveMonitor,
            unitOfWork,
            dateTimeProvider,
            cancellationToken);

        return new ScheduleRun(
            schedule.Id,
            schedule.Action,
            group?.Name,
            [.. members.Select(drive => drive.Id)],
            outcome);
    }

    private static bool IsPinnedWithoutAwayAddress(Drive drive) =>
        drive.HomeNetworkId is not null && drive.RemoteHost is null;
}
