namespace Helix.Application.Abstractions.Files;

public sealed record FileProgress(FilePhase Phase, int Done, int Total, long BytesDone, long BytesTotal)
{
    public double Fraction => BytesTotal > 0
        ? Math.Clamp((double)BytesDone / BytesTotal, 0, 1)
        : Total > 0 ? Math.Clamp((double)Done / Total, 0, 1) : 0;
}
