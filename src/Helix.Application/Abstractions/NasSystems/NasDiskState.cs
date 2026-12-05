namespace Helix.Application.Abstractions.NasSystems;

public enum NasDiskState
{
    Unknown = 0,
    Normal = 1,
    Warning = 2,
    Critical = 3,
    Failure = 4,
    Locked = 5
}
