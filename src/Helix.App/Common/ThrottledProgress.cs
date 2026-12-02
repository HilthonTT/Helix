namespace Helix.App.Common;

internal sealed class ThrottledProgress<T>(Action<T> report, TimeSpan interval) : IProgress<T>
{
    private long _lastTicks;

    public void Report(T value)
    {
        long now = Environment.TickCount64;
        long last = Interlocked.Read(ref _lastTicks);

        if (now - last < interval.TotalMilliseconds ||
            Interlocked.CompareExchange(ref _lastTicks, now, last) != last)
        {
            return;
        }

        MainThread.BeginInvokeOnMainThread(() => report(value));
    }
}
