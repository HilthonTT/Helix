using Helix.App.Models;
using Helix.Application.Features.Auditlogs.Contracts;
using Helix.Tui.Services;
using Terminal.Gui.Drawing;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Helix.Tui.Views;

internal sealed class HistoryDialog : Dialog
{
    private const int Entries = 200;

    private readonly TableView _table;
    private readonly Label _message;

    public HistoryDialog(HelixSession session)
    {
        Title = AppResources.Auditlogs;
        BorderStyle = LineStyle.Rounded;
        ShadowStyle = ShadowStyles.None;
        Width = Dim.Percent(90);
        Height = Dim.Percent(80);

        _table = new TableView
        {
            Width = Dim.Fill(),
            Height = Dim.Fill(1),
            FullRowSelect = true,
            MultiSelect = false,
            CollectionNavigator = null!,
        };

        _table.Style.ShowHorizontalHeaderOverline = false;
        _table.Style.ShowHorizontalHeaderUnderline = true;
        _table.Style.ShowVerticalCellLines = false;
        _table.Style.ShowVerticalHeaderLines = false;
        _table.Style.ExpandLastColumn = true;

        _message = new Label { X = 1, Y = 1, Width = Dim.Fill(1) };

        Add(_table, _message);

        this.AddCloseButton();

        Initialized += (_, _) =>
        {
            _table.SetFocus();

            this.Run(
                session,
                () => session.GetHistoryAsync(Entries),
                Show,
                () => _message.Text = AppResources.UnexpectedError);
        };
    }

    private void Show(Result<AuditlogPage> result)
    {
        if (result.IsFailure)
        {
            _message.Text = ErrorText.For(result.Error);

            return;
        }

        AuditlogDisplay[] entries = [.. result.Value.Items.Select(entry => new AuditlogDisplay(entry))];

        if (entries.Length == 0)
        {
            _message.Text = AppResources.NoAuditlogsTitle;

            return;
        }

        _table.Table = new EnumerableTableSource<AuditlogDisplay>(entries, new Dictionary<string, Func<AuditlogDisplay, object>>
        {
            [AppResources.Date] = entry => entry.Timestamp,
            [AppResources.Message] = entry => entry.Description.ReplaceLineEndings(" "),
        });
    }
}
