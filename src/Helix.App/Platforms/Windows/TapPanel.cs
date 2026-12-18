using Helix.App.Behaviors;
using Microsoft.Maui.Platform;
using Microsoft.UI.Xaml.Automation.Peers;

namespace Helix.App.WinUI;

internal sealed partial class TapPanel : ContentPanel
{
    public TapPanel()
    {
        RegisterPropertyChangedCallback(IsTabStopProperty, (_, _) => LeaveTabOrderInsideRow());

        Loaded += (_, _) => LeaveTabOrderInsideRow();
    }

    internal Border? Border => CrossPlatformLayout as Border;

    internal bool IsTappable => Taps.Any();

    private IEnumerable<TapGestureRecognizer> Taps =>
        Border?.GestureRecognizers
            .OfType<TapGestureRecognizer>()
            .Where(tap => tap.NumberOfTapsRequired == 1 && tap.Buttons.HasFlag(ButtonsMask.Primary)) ?? [];

    private void LeaveTabOrderInsideRow()
    {
        if (IsTabStop && Border is { } border && RowFocus.IsInsideRow(border))
        {
            IsTabStop = false;
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() =>
        IsTappable ? new TapPanelAutomationPeer(this) : base.OnCreateAutomationPeer();

    internal void Activate()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (Border is not { IsEnabled: true, InputTransparent: false } border)
            {
                return;
            }

            foreach (TapGestureRecognizer tap in Taps.ToArray())
            {
                tap.SendTapped(border, _ => Point.Zero);
            }
        });
    }

    internal void AnnounceState(bool? before, bool? after)
    {
        if (FrameworkElementAutomationPeer.FromElement(this) is TapPanelAutomationPeer peer)
        {
            peer.AnnounceState(before, after);
        }
    }
}
