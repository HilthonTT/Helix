using Helix.Domain.Drives;

namespace Helix.Application.Core.Drives;

public static class ServerAccounts
{
    private static readonly HashSet<string> OutOfReachReasons =
    [
        MountErrors.TimedOut.Code,
        MountErrors.ServerNotResponding.Code,
        MountErrors.ServerDown.Code,
        MountErrors.NetworkDown.Code,
        MountErrors.NoNetwork.Code,
        MountErrors.NetworkPathNotFound.Code,
    ];

    public static IReadOnlyList<Drive> SharingAccountWith(Drive drive, IEnumerable<Drive> drives) =>
    [
        .. drives.Where(candidate =>
            candidate.Protocol.UsesCredentials() &&
            candidate.IsOnSameServerAs(drive.Host) &&
            string.Equals(candidate.Username, drive.Username, StringComparison.OrdinalIgnoreCase)),
    ];

    public static bool IsOutOfReach(Error error) =>
        error.Code == DriveErrors.HostUnreachableCode ||
        (error.Code == DriveErrors.FailedToConnectCode &&
            error.Arguments.Count > 0 &&
            error.Arguments[0] is Error reason &&
            OutOfReachReasons.Contains(reason.Code));
}
