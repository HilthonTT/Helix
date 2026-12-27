using Helix.Domain.Drives;

namespace Helix.Tui.Models;

internal sealed record DriveForm(
    string Letter,
    DriveProtocol Protocol,
    string Host,
    string Name,
    string Username,
    string Password,
    bool AutoConnect);
