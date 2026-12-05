using Helix.Application.Abstractions.NasSystems;
using Helix.Application.Core.NasSystems;
using Helix.Domain.NasSystems;

namespace Helix.Application.Features.NasSystems.Contracts;

public sealed record NasSystemReport(
    Guid NasSystemId,
    string Name,
    NasVendor Vendor,
    NasSystemStatus Status,
    IReadOnlyList<NasIssue> Issues,
    DateTime MeasuredOnUtc);
