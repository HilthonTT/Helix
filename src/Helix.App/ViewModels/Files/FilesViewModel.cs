using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Globalization;

namespace Helix.App.ViewModels.Files;

public sealed partial class FilesViewModel : BaseViewModel
{
    public const int SyncSection = 0;

    public const int SizesSection = 1;

    public const int CompareSection = 2;

    public const int DuplicatesSection = 3;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSync))]
    [NotifyPropertyChangedFor(nameof(IsSizes))]
    [NotifyPropertyChangedFor(nameof(IsCompare))]
    [NotifyPropertyChangedFor(nameof(IsDuplicates))]
    public partial int Section { get; set; }

    public bool IsSync => Section == SyncSection;

    public bool IsSizes => Section == SizesSection;

    public bool IsCompare => Section == CompareSection;

    public bool IsDuplicates => Section == DuplicatesSection;

    [RelayCommand]
    private void ShowSection(string section)
    {
        if (int.TryParse(section, NumberStyles.None, CultureInfo.InvariantCulture, out int value) &&
            value is >= SyncSection and <= DuplicatesSection)
        {
            Section = value;
        }
    }
}
