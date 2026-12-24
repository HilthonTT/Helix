using FluentAssertions;
using Helix.Infrastructure.Platform;
using System.Text;

namespace Infrastructure.UnitTests.Platform;

public sealed class WindowsShortcutTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"helix-shortcut-{Guid.NewGuid():N}");

    [Theory]
    [InlineData("plain")]
    [InlineData("Łukasz")]
    [InlineData("日本")]
    public void Create_Should_KeepTheTarget_WhateverThePathIsWrittenIn(string name)
    {
        string folder = Directory.CreateDirectory(Path.Combine(_folder, name)).FullName;
        string target = Path.Combine(folder, "Helix.exe");
        string shortcut = Path.Combine(folder, "Helix.lnk");
        File.WriteAllText(target, string.Empty);

        WindowsShortcut.Create(shortcut, target, "Helix");

        File.Exists(shortcut).Should().BeTrue();
        ContainsUtf16(File.ReadAllBytes(shortcut), name).Should().BeTrue();
    }

    private static bool ContainsUtf16(byte[] content, string text) =>
        content.AsSpan().IndexOf(Encoding.Unicode.GetBytes(text)) >= 0;

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }
}
