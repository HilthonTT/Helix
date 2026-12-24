using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Versioning;

namespace Helix.Infrastructure.Platform;

[SupportedOSPlatform("windows")]
internal static class WindowsShortcut
{
    private static readonly Guid ShellLinkClass = new("00021401-0000-0000-C000-000000000046");

    public static void Create(string shortcutPath, string targetPath, string description)
    {
        Type shellLinkType = Type.GetTypeFromCLSID(ShellLinkClass, throwOnError: true)!;

        object link = Activator.CreateInstance(shellLinkType)
            ?? throw new InvalidOperationException("The shell link object could not be created.");

        try
        {
            var shellLink = (IShellLinkW)link;

            shellLink.SetPath(targetPath);
            shellLink.SetWorkingDirectory(Path.GetDirectoryName(targetPath)
                ?? throw new InvalidOperationException("Unable to determine the working directory."));
            shellLink.SetDescription(description);

            ((IPersistFile)link).Save(shortcutPath, true);
        }
        finally
        {
            Marshal.ReleaseComObject(link);
        }
    }

    [ComImport]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW
    {
        void GetPath(IntPtr file, int length, IntPtr findData, uint flags);

        void GetIDList(out IntPtr idList);

        void SetIDList(IntPtr idList);

        void GetDescription(IntPtr name, int length);

        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);

        void GetWorkingDirectory(IntPtr directory, int length);

        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string directory);

        void GetArguments(IntPtr arguments, int length);

        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);

        void GetHotkey(out short hotkey);

        void SetHotkey(short hotkey);

        void GetShowCmd(out int showCommand);

        void SetShowCmd(int showCommand);

        void GetIconLocation(IntPtr iconPath, int length, out int index);

        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string iconPath, int index);

        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);

        void Resolve(IntPtr window, uint flags);

        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }
}
