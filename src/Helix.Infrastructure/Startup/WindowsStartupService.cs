using Helix.Application.Abstractions.Startup;
using Helix.Infrastructure.Platform;
using System.Runtime.Versioning;

namespace Helix.Infrastructure.Startup;

[SupportedOSPlatform("windows")]
internal sealed class WindowsStartupService : IStartupService
{
    private const string ShortcutName = "Helix.lnk";

    private static readonly string StartupFolder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
    private static readonly string ShortcutPath = Path.Combine(StartupFolder, ShortcutName);

    public bool IsSetToStartup()
    {
        return File.Exists(ShortcutPath);
    }

    public void ToggleStartup(bool value)
    {
        if (value)
        {
            CreateStartupShortcut();
        }
        else
        {
            DeleteShortcut();
        }
    }

    private static void CreateStartupShortcut()
    {
        Ensure.NotNull(StartupFolder, nameof(StartupFolder));

        string? processPath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(processPath) || !File.Exists(processPath))
            throw new InvalidOperationException("The process path is null or invalid.");

        try
        {
            WindowsShortcut.Create(ShortcutPath, processPath, "Helix startup shortcut.");
        }
        catch (Exception ex)
        {
            throw new IOException("Failed to create startup shortcut.", ex);
        }
    }

    private static void DeleteShortcut()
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
            throw new IOException("Failed to delete the startup shortcut.", ex);
        }
    }
}
