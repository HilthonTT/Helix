namespace Helix.Application.Abstractions.NasSystems;

public sealed record NasFan(string Name, int? Rpm, bool HasAlert);
