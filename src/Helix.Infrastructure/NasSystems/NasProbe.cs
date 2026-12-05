using Helix.Application.Abstractions.NasSystems;

namespace Helix.Infrastructure.NasSystems;

internal sealed record NasProbe(NasDetection? Detection, bool Answered)
{
    public static readonly NasProbe Silent = new(null, false);
}
