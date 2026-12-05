using Helix.Application.Abstractions.NasSystems;

namespace Helix.Infrastructure.NasSystems;

internal sealed record NasSession(NasCredential Credential, string Token);
