using Helix.Tui.Services;
using Terminal.Gui.App;
using Terminal.Gui.ViewBase;

namespace Helix.Tui.Views;

internal static class ViewTasks
{
    public static void Run<T>(this View view, HelixSession session, Func<Task<T>> work, Action<T> show, Action failed)
    {
        IApplication? app = view.App;

        _ = Task.Run(async () =>
        {
            try
            {
                T result = await work();

                app?.Invoke(() => show(result));
            }
            catch (Exception ex)
            {
                session.Log(ex);
                app?.Invoke(failed);
            }
        });
    }
}
