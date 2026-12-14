namespace Helix.Application.Features.Drives.Contracts;

public sealed record ServerCredentialChange(
    IReadOnlyList<Guid> DriveIds,
    IReadOnlyList<string> Letters,
    bool Checked,
    int NasSystemsUpdated);
