namespace Helix.Application.Features.Drives.Contracts;

public sealed record DriveUpdate(Error? RemountError = null);
