using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace Helix.App.WinUI;

internal sealed partial class TapBorderHandler : BorderHandler
{
    protected override ContentPanel CreatePlatformView() => new TapPanel { CrossPlatformLayout = VirtualView };
}
