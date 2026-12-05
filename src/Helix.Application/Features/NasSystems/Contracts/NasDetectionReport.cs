using Helix.Domain.NasSystems;

namespace Helix.Application.Features.NasSystems.Contracts;

public sealed record NasDetectionReport(IReadOnlyList<NasSystem> Found, int Removed);
