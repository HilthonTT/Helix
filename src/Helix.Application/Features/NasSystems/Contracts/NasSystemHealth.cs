using Helix.Application.Abstractions.NasSystems;
using Helix.Application.Core.NasSystems;

namespace Helix.Application.Features.NasSystems.Contracts;

public sealed record NasSystemHealth(
    Guid NasSystemId,
    string Name,
    NasSystemStatus? Status,
    Error? Error,
    IReadOnlyList<NasIssue> Issues)
{
    public bool IsReachable => Status is not null;
}
