using Helix.Application.Abstractions.Connector;
using Helix.Domain.Drives;

namespace Helix.Application.Core.NasSystems;

public static class NasRouting
{
    public static async Task<string> AddressAsync(
        string host,
        IEnumerable<Drive> drives,
        IDriveRouter driveRouter,
        CancellationToken cancellationToken)
    {
        Drive? drive = drives
            .Where(candidate => candidate.IsOnSameServerAs(host) && candidate.RemoteHost is not null)
            .OrderByDescending(candidate => candidate.LastConnectedOnUtc ?? DateTime.MinValue)
            .FirstOrDefault();

        if (drive is null)
        {
            return host;
        }

        Result<DriveRoute> route = await driveRouter.RouteAsync(drive, cancellationToken: cancellationToken);

        return route.IsSuccess ? route.Value.Host : host;
    }
}
