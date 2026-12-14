using Helix.Domain.Drives;

namespace Helix.Application.Core.Drives;

public static class ServerAccounts
{
    public static IReadOnlyList<Drive> SharingAccountWith(Drive drive, IEnumerable<Drive> drives) =>
    [
        .. drives.Where(candidate =>
            candidate.Protocol.UsesCredentials() &&
            candidate.IsOnSameServerAs(drive.Host) &&
            string.Equals(candidate.Username, drive.Username, StringComparison.OrdinalIgnoreCase)),
    ];
}
