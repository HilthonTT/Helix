namespace Helix.Application.Abstractions.NasSystems;

public sealed record NasCredential(string Username, string Password)
{
    public override string ToString() => nameof(NasCredential);
}
