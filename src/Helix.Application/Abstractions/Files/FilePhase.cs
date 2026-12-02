namespace Helix.Application.Abstractions.Files;

public enum FilePhase
{
    Scanning = 0,

    Hashing = 1,

    Copying = 2,

    Deleting = 3,
}
