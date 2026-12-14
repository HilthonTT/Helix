namespace Helix.App.Models;

internal sealed record ScheduleTargetOption(Guid? DriveGroupId, string Name, Guid? SyncJobId = null);
