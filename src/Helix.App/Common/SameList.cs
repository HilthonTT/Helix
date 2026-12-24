namespace Helix.App.Common;

internal static class SameList
{
    public static IReadOnlyList<T> Keep<T>(IReadOnlyList<T> current, IReadOnlyList<T> next) =>
        current.SequenceEqual(next) ? current : next;
}
