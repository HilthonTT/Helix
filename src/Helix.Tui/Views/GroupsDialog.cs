using Helix.Domain.DriveGroups;
using Helix.Tui.Services;
using System.Collections.ObjectModel;
using Terminal.Gui.Drawing;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Helix.Tui.Views;

internal sealed class GroupsDialog : Dialog
{
    private readonly ListView _list;
    private readonly Label _message;

    private List<DriveGroup> _groups = [];

    public GroupsDialog(HelixSession session)
    {
        Title = AppResources.YourGroups;
        BorderStyle = LineStyle.Rounded;
        ShadowStyle = ShadowStyles.None;
        Width = 60;
        Height = 16;

        _list = new ListView { X = 1, Y = 1, Width = Dim.Fill(1), Height = Dim.Fill(1) };
        _message = new Label { X = 1, Y = 1, Width = Dim.Fill(1), Visible = false };

        _list.Accepting += (_, e) =>
        {
            e.Handled = true;
            Choose(disconnects: false);
        };

        Add(_list, _message);

        this.AddButton(AppResources.Close, RequestStop);
        this.AddButton(AppResources.Disconnect, () => Choose(disconnects: true));
        this.AddButton(AppResources.Connect, () => Choose(disconnects: false), isDefault: true);

        Initialized += (_, _) => this.Run(
            session,
            session.GetGroupsAsync,
            Show,
            () => Say(AppResources.UnexpectedError));
    }

    public DriveGroup? Chosen { get; private set; }

    public bool Disconnects { get; private set; }

    private void Show(Result<List<DriveGroup>> result)
    {
        if (result.IsFailure)
        {
            Say(ErrorText.For(result.Error));

            return;
        }

        if (result.Value.Count == 0)
        {
            Say(AppResources.TuiNoGroups);

            return;
        }

        _groups = result.Value;
        _list.SetSource(new ObservableCollection<string>(_groups.Select(group =>
            $"{group.Name}  ({string.Format(AppResources.GroupMemberCount, group.DriveIds.Count)})")));
        _list.SelectedItem = 0;
        _list.SetFocus();
    }

    private void Say(string text)
    {
        _list.Visible = false;
        _message.Visible = true;
        _message.Text = text;
    }

    private void Choose(bool disconnects)
    {
        if (_list.SelectedItem is not int index || index < 0 || index >= _groups.Count)
        {
            return;
        }

        Chosen = _groups[index];
        Disconnects = disconnects;

        RequestStop();
    }
}
