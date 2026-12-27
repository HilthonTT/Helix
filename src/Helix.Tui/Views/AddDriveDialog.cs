using Helix.App.Models;
using Helix.Domain.Drives;
using Helix.Tui.Models;
using Helix.Tui.Services;
using Helix.Tui.Theming;
using System.Collections.ObjectModel;
using Terminal.Gui.Drawing;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Helix.Tui.Views;

internal sealed class AddDriveDialog : Dialog
{
    private const int LabelWidth = 20;

    private readonly HelixSession _session;
    private readonly TextField _letter;
    private readonly DropDownList _protocol;
    private readonly TextField _host;
    private readonly TextField _name;
    private readonly TextField _username;
    private readonly TextField _password;
    private readonly CheckBox _autoConnect;
    private readonly Label _message;

    private int _row = 1;
    private bool _busy;

    public AddDriveDialog(HelixSession session)
    {
        _session = session;

        Title = AppResources.AddDrive;
        BorderStyle = LineStyle.Rounded;
        ShadowStyle = ShadowStyles.None;
        Width = 72;
        Height = 20;

        _letter = AddField(AppResources.Letter, new TextField(), 4);
        _protocol = AddField(AppResources.Protocol, new DropDownList
        {
            Source = new ListWrapper<string>(new ObservableCollection<string>(DriveProtocolText.Names)),
            ReadOnly = true,
            Text = DriveProtocolText.Names[0],
        });
        _host = AddField(AppResources.NasHost, new TextField());
        _name = AddField(AppResources.DriveName, new TextField());
        _username = AddField(AppResources.NasUsername, new TextField());
        _password = AddField(AppResources.NasPassword, new TextField { Secret = true });

        _autoConnect = new CheckBox
        {
            X = LabelWidth + 1,
            Y = _row,
            Text = AppResources.AutoConnectDrive,
            Value = CheckState.Checked,
        };

        _message = new Label { X = 1, Y = _row + 2, Width = Dim.Fill(1), Height = 3 };
        _message.TextFormatter.WordWrap = true;

        Add(_autoConnect, _message);

        this.AddButton(AppResources.Cancel, RequestStop);
        this.AddButton(AppResources.TestConnection, Test);
        this.AddButton(AppResources.Save, Save, isDefault: true);

        Initialized += (_, _) =>
        {
            _host.SetFocus();

            this.Run(
                session,
                session.GetFreeLettersAsync,
                letters =>
                {
                    if (letters.IsSuccess && letters.Value.Count > 0 && _letter.Text.Length == 0)
                    {
                        _letter.Text = letters.Value[^1];
                    }
                },
                () => { });
        };
    }

    public ActionOutcome? Added { get; private set; }

    private TField AddField<TField>(string label, TField field, int? width = null)
        where TField : View
    {
        field.X = LabelWidth + 1;
        field.Y = _row;
        field.Width = width is int columns ? columns : Dim.Fill(1);

        field.Accepting += (_, e) =>
        {
            e.Handled = true;

            if (field is not DropDownList)
            {
                Save();
            }
        };

        Add(new Label { Text = label, X = 1, Y = _row, Width = LabelWidth }, field);

        _row += 1;

        return field;
    }

    private DriveForm Read() => new(
        _letter.Text.Trim().TrimEnd(':').ToUpperInvariant(),
        DriveProtocolText.FromIndex(DriveProtocolText.Names.ToList().IndexOf(_protocol.Text)),
        _host.Text.Trim(),
        _name.Text.Trim(),
        _username.Text.Trim(),
        _password.Text,
        _autoConnect.Value == CheckState.Checked);

    private void Test() => Submit(_session.TestAsync, Say, AppResources.Connecting);

    private void Save() => Submit(_session.CreateAsync, outcome =>
    {
        if (!outcome.Succeeded)
        {
            Say(outcome);

            return;
        }

        Added = outcome;
        RequestStop();
    }, string.Empty);

    private void Submit(Func<DriveForm, Task<ActionOutcome>> action, Action<ActionOutcome> finish, string progress)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        _message.SetScheme(TuiTheme.Colored(TuiTheme.Muted, TuiTheme.Surface));
        _message.Text = progress;

        DriveForm form = Read();

        void Finish(ActionOutcome outcome)
        {
            _busy = false;
            finish(outcome);
        }

        this.Run(
            _session,
            () => action(form),
            Finish,
            () => Finish(new ActionOutcome(false, AppResources.UnexpectedError)));
    }

    private void Say(ActionOutcome outcome)
    {
        _message.SetScheme(TuiTheme.Colored(outcome.Succeeded ? TuiTheme.Success : TuiTheme.Danger, TuiTheme.Surface));
        _message.Text = outcome.Message;
    }
}
