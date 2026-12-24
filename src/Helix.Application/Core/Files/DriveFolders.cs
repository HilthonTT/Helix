using Helix.Application.Abstractions.Connector;
using Helix.Domain.Drives;

namespace Helix.Application.Core.Files;

internal static class DriveFolders
{
    public static bool IsOnADisconnectedDrive(
        string path,
        IEnumerable<Drive> drives,
        INasConnector nasConnector,
        StringComparison comparison) =>
        drives.Any(drive =>
            FolderPaths.Normalize(nasConnector.GetMountPath(drive.Letter)) is { IsSuccess: true } mountPath &&
            FolderPaths.IsInside(path, mountPath.Value, comparison) &&
            !nasConnector.IsConnected(drive.Letter));
}
