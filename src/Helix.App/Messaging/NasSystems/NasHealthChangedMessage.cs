using Helix.Application.Features.NasSystems.Contracts;

namespace Helix.App.Messaging.NasSystems;

internal sealed record NasHealthChangedMessage(IReadOnlyList<NasSystemHealth> Systems);
