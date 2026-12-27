using Helix.Tui.Services;
using Helix.Tui.Theming;
using Terminal.Gui.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Helix.Tui.Views;

internal sealed class SignInView : Runnable
{
    private const int FormWidth = 46;

    private readonly HelixSession _session;
    private readonly TextField _username;
    private readonly TextField _password;
    private readonly Button _submit;
    private readonly Label _message;

    private bool _busy;

    public SignInView(HelixSession session)
    {
        _session = session;

        var form = new FrameView
        {
            Title = "Helix",
            BorderStyle = LineStyle.Rounded,
            X = Pos.Center(),
            Y = Pos.Center(),
            Width = FormWidth,
            Height = 14,
        };

        form.Padding.Thickness = new Thickness(2, 1, 2, 0);

        var usernameLabel = new Label { Text = AppResources.Username };
        _username = new TextField { Y = 1, Width = Dim.Fill() };

        var passwordLabel = new Label { Text = AppResources.Password, Y = 3 };
        _password = new TextField { Y = 4, Width = Dim.Fill(), Secret = true };

        _submit = new Button { Text = AppResources.Login, Y = 6, IsDefault = true, ShadowStyle = ShadowStyles.None };

        var quit = new Button { Text = AppResources.TuiQuit, X = Pos.Right(_submit) + 1, Y = 6, ShadowStyle = ShadowStyles.None };

        _message = new Label { Y = 8, Width = Dim.Fill(), Height = 2 };
        _message.TextFormatter.WordWrap = true;
        _message.SetScheme(TuiTheme.Colored(TuiTheme.Danger));

        _username.Accepting += (_, e) =>
        {
            e.Handled = true;
            _password.SetFocus();
        };

        _password.Accepting += (_, e) =>
        {
            e.Handled = true;
            Submit();
        };

        _submit.Accepting += (_, e) =>
        {
            e.Handled = true;
            Submit();
        };

        quit.Accepting += (_, e) =>
        {
            e.Handled = true;
            RequestStop();
        };

        form.Add(usernameLabel, _username, passwordLabel, _password, _submit, quit, _message);

        Add(form);

        Initialized += (_, _) => _username.SetFocus();
    }

    public bool SignedIn { get; private set; }

    private void Submit()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        _submit.Enabled = false;
        _message.Text = string.Empty;

        string username = _username.Text;
        string password = _password.Text;

        this.Run(
            _session,
            async () =>
            {
                Result result = await _session.SignInAsync(username, password);

                if (result.IsSuccess && await _session.GetSettingsAsync() is { IsSuccess: true } settings)
                {
                    CultureSwitcher.SwitchCulture(settings.Value.Language);
                }

                return result;
            },
            result => Finish(result.IsSuccess, result.IsSuccess ? string.Empty : ErrorText.For(result.Error)),
            () => Finish(false, AppResources.UnexpectedError));
    }

    private void Finish(bool signedIn, string message)
    {
        _busy = false;
        _submit.Enabled = true;

        if (signedIn)
        {
            SignedIn = true;
            RequestStop();

            return;
        }

        _message.Text = message;
        _password.Text = string.Empty;
        _password.SetFocus();
    }
}
