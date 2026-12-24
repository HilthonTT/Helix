using Helix.Application.Abstractions.Desktop;
using Helix.Infrastructure.Platform;
using System.Runtime.Versioning;

namespace Helix.Infrastructure.Desktop;

[SupportedOSPlatform("windows")]
internal sealed class WindowsDesktopService : IDesktopService
{
    private const string ShortcutName = "Helix.lnk";
    private static readonly string DesktopFolder = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
    private static readonly string ShortcutPath = Path.Combine(DesktopFolder, ShortcutName);

    public void ToggleDesktopShortcut(bool value)
    {
        if (value)
        {
            CreateDesktopShortcut();
        }
        else
        {
            DeleteDesktopShortcut();
        }
    }

    private static void CreateDesktopShortcut()
    {
        Ensure.NotNull(DesktopFolder, nameof(DesktopFolder));

        string? processPath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(processPath) || !File.Exists(processPath))
        {
            throw new InvalidOperationException("The process path is null or invalid.");
        }

        try
        {
            WindowsShortcut.Create(ShortcutPath, processPath, "Helix desktop shortcut.");
        }
        catch (Exception ex)
        {
            throw new IOException("Failed to create desktop shortcut.", ex);
        }
    }

    private static void DeleteDesktopShortcut()
    {
        try
        {
            if (File.Exists(ShortcutPath))
            {
                File.Delete(ShortcutPath);
            }
        }
        catch (Exception ex)
        {
            throw new IOException("Failed to delete desktop shortcut.", ex);
        }
    }
}
