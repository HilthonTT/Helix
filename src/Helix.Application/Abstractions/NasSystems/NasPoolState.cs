namespace Helix.Application.Abstractions.NasSystems;

public enum NasPoolState
{
    Unknown = 0,
    Normal = 1,
    Busy = 2,
    Rebuilding = 3,
    Warning = 4,
    Degraded = 5,
    Corrupted = 6
}
