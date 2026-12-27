using FluentAssertions;
using Helix.Infrastructure.Time;
using Microsoft.Extensions.Logging.Abstractions;
using System.Runtime.InteropServices;

namespace Infrastructure.UnitTests.Time;

public sealed class WindowsIdleTimeProviderTests
{
    [Fact]
    public void GetIdleTime_Should_CountOnTheClockTheLastInputWasStampedWith()
    {
        var info = new LastInputInfo { Size = 8 };
        GetLastInputInfo(ref info).Should().BeTrue();
        uint expected = unchecked(GetTickCount() - info.Time);

        TimeSpan idle = new WindowsIdleTimeProvider(NullLogger<WindowsIdleTimeProvider>.Instance).GetIdleTime();

        idle.Should().BeLessThanOrEqualTo(TimeSpan.FromMilliseconds(expected) + TimeSpan.FromSeconds(5));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo
    {
        public uint Size;
        public uint Time;
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetTickCount();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetLastInputInfo(ref LastInputInfo info);
}
