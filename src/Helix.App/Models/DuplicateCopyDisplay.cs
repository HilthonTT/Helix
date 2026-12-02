using CommunityToolkit.Mvvm.ComponentModel;

namespace Helix.App.Models;

public sealed partial class DuplicateCopyDisplay(string path, bool isKept) : ObservableObject
{
    public string Path { get; } = path;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRemoved))]
    public partial bool IsKept { get; set; } = isKept;

    public bool IsRemoved => !IsKept;
}
