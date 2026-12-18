using Helix.App.Behaviors;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;

namespace Helix.App.WinUI;

internal sealed partial class TapPanelAutomationPeer(TapPanel panel)
    : FrameworkElementAutomationPeer(panel), IInvokeProvider, ISelectionItemProvider, IToggleProvider
{
    private const int FirstIconGlyph = 0xE000;
    private const int LastIconGlyph = 0xF8FF;

    private Border? Border => panel.Border;

    private bool? Selected => Border is { } border ? Tap.GetSelected(border) : null;

    private bool? Checked => Border is { } border ? Tap.GetChecked(border) : null;

    public bool IsSelected => Selected == true;

    public IRawElementProviderSimple? SelectionContainer => null;

    public ToggleState ToggleState => Checked == true ? ToggleState.On : ToggleState.Off;

    public void Invoke() => panel.Activate();

    public void Select() => panel.Activate();

    public void AddToSelection() => panel.Activate();

    public void RemoveFromSelection()
    {
    }

    public void Toggle() => panel.Activate();

    internal void AnnounceState(bool? before, bool? after)
    {
        if (Selected is not null)
        {
            RaisePropertyChangedEvent(
                SelectionItemPatternIdentifiers.IsSelectedProperty,
                before == true,
                after == true);
        }
        else if (Checked is not null)
        {
            RaisePropertyChangedEvent(
                TogglePatternIdentifiers.ToggleStateProperty,
                before == true ? ToggleState.On : ToggleState.Off,
                after == true ? ToggleState.On : ToggleState.Off);
        }
    }

    protected override AutomationControlType GetAutomationControlTypeCore() =>
        Selected is not null ? AutomationControlType.RadioButton
        : Checked is not null ? AutomationControlType.CheckBox
        : AutomationControlType.Button;

    protected override object? GetPatternCore(PatternInterface patternInterface) => patternInterface switch
    {
        PatternInterface.SelectionItem when Selected is not null => this,
        PatternInterface.Toggle when Checked is not null => this,
        PatternInterface.Invoke when Selected is null && Checked is null => this,
        _ => base.GetPatternCore(patternInterface),
    };

    protected override string GetClassNameCore() => nameof(TapPanel);

    protected override bool IsEnabledCore() => Border?.IsEnabled ?? false;

    protected override void SetFocusCore() => panel.Focus(FocusState.Keyboard);

    protected override bool IsControlElementCore() => true;

    protected override bool IsContentElementCore() => true;

    protected override string GetNameCore()
    {
        string name = base.GetNameCore();

        if (!string.IsNullOrWhiteSpace(name))
        {
            return name;
        }

        string text = VisibleText();

        return text.Length > 0 ? text : ToolTip();
    }

    protected override string GetHelpTextCore()
    {
        string help = base.GetHelpTextCore();

        if (!string.IsNullOrWhiteSpace(help))
        {
            return help;
        }

        string tip = ToolTip();

        return tip == GetNameCore() ? string.Empty : tip;
    }

    private string ToolTip() =>
        Border is { } border && ToolTipProperties.GetText(border) is string tip ? tip : string.Empty;

    private string VisibleText() =>
        string.Join(", ", Labels(Border?.Content).Select(label => label.Text!.Trim()));

    private static IEnumerable<Label> Labels(IView? view)
    {
        if (view is not VisualElement { IsVisible: true })
        {
            return [];
        }

        return view switch
        {
            Label label => IsReadable(label.Text) ? [label] : [],
            Layout layout => layout.Children.SelectMany(Labels),
            ContentView content => Labels(content.Content),
            Border border when !border.GestureRecognizers.OfType<TapGestureRecognizer>().Any() => Labels(border.Content),
            _ => [],
        };
    }

    private static bool IsReadable(string? text) =>
        !string.IsNullOrWhiteSpace(text) && text.Any(character => character is < (char)FirstIconGlyph or > (char)LastIconGlyph);
}
