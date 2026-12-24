using Helix.App.Behaviors;
using Microsoft.Maui.Platform;
using Microsoft.UI.Xaml.Automation.Peers;
using Path = Microsoft.UI.Xaml.Shapes.Path;
using Shape = Microsoft.UI.Xaml.Shapes.Shape;

namespace Helix.App.WinUI;

internal sealed partial class TapPanel : ContentPanel
{
    private readonly Path? _stroke;

    private bool _isAligningStroke;

    public TapPanel()
    {
        _stroke = Children.OfType<Path>().FirstOrDefault();
        _stroke?.RegisterPropertyChangedCallback(RenderTransformProperty, (_, _) => AlignStroke());
        _stroke?.RegisterPropertyChangedCallback(Shape.StrokeThicknessProperty, (_, _) => AlignStroke());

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

    private void AlignStroke()
    {
        if (_isAligningStroke ||
            _stroke is not { StrokeThickness: > 0 and double thickness } ||
            Border is not IBorderStroke { Shape: { } shape } ||
            ActualWidth <= 0 ||
            ActualHeight <= 0)
        {
            return;
        }

        _isAligningStroke = true;

        try
        {
            _stroke.UpdateBorderShape(shape, ActualWidth + thickness, ActualHeight + thickness);
            _stroke.RenderTransform = null;
        }
        finally
        {
            _isAligningStroke = false;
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
