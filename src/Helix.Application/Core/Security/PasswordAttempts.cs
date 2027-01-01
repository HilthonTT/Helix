using System.Collections.Concurrent;

namespace Helix.Application.Core.Security;

public static class PasswordAttempts
{
    private const int FreeAttempts = 3;
    private const int MaxDelaySeconds = 30;

    private static readonly ConcurrentDictionary<string, int> Failures = new(StringComparer.OrdinalIgnoreCase);

    public static TimeSpan Failed(string username)
    {
        int failures = Failures.AddOrUpdate(username.Trim(), 1, (_, count) => count + 1);

        return failures <= FreeAttempts
            ? TimeSpan.Zero
            : TimeSpan.FromSeconds(Math.Min(MaxDelaySeconds, Math.Pow(2, failures - FreeAttempts)));
    }

    public static void Succeeded(string username) => Failures.TryRemove(username.Trim(), out _);
}
