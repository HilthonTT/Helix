using System.Collections.Concurrent;

namespace Helix.Application.Core.Files;

internal static class SyncJobGate
{
    private static readonly ConcurrentDictionary<Guid, byte> Running = new();

    public static bool TryEnter(Guid syncJobId) => Running.TryAdd(syncJobId, 0);

    public static bool IsRunning(Guid syncJobId) => Running.ContainsKey(syncJobId);

    public static void Exit(Guid syncJobId) => Running.TryRemove(syncJobId, out _);
}
