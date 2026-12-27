using Helix.Tui.Services;
using Helix.Tui.Startup;
using Helix.Tui.Theming;
using Helix.Tui.Views;
using System.Globalization;
using System.Text;
using Terminal.Gui.App;

AppResources.Culture = CultureInfo.CurrentUICulture;
Console.OutputEncoding = Encoding.UTF8;

if (args.Length > 0)
{
    Console.WriteLine("helix-tui manages your Helix drives in the terminal. Run it without arguments.");

    return args[0] is "--help" or "-h" or "/?" ? 0 : 1;
}

if (Console.IsInputRedirected || Console.IsOutputRedirected)
{
    Console.Error.WriteLine("helix-tui needs an interactive terminal.");

    return 1;
}

using TuiHost host = await TuiHost.StartAsync();

if (host.Problem is not null)
{
    Console.Error.WriteLine(host.Problem);

    return 1;
}

var session = new HelixSession(host.Services);

TuiTheme.Apply();

using IApplication app = Terminal.Gui.App.Application.Create();
app.Init();

while (true)
{
    using var signIn = new SignInView(session);
    app.Run(signIn);

    if (!signIn.SignedIn)
    {
        return 0;
    }

    using var drives = new DrivesView(session);
    app.Run(drives);

    session.SignOut();

    if (!drives.SignedOut)
    {
        return 0;
    }
}
