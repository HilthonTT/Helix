using CommunityToolkit.Mvvm.ComponentModel;
using Helix.App.Resources.Languages;
using Helix.Application.Features.Files.Contracts;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Helix.App.Models;

public sealed partial class DuplicateSetDisplay : ObservableObject
{
    public DuplicateSetDisplay(DuplicateSet set)
    {
        Set = set;
        Heading = string.Format(
            CultureInfo.CurrentCulture,
            AppResources.DuplicateSetHeading,
            set.Paths.Count,
            ByteText.Format(set.Length),
            ByteText.Format(set.WastedBytes));

        Copies = [.. set.Paths.Select((path, index) => new DuplicateCopyDisplay(path, index == 0))];
    }

    public DuplicateSet Set { get; }

    public string Heading { get; }

    public ObservableCollection<DuplicateCopyDisplay> Copies { get; }

    [ObservableProperty]
    public partial bool IsRemoving { get; set; }

    public string KeptPath => Copies.First(copy => copy.IsKept).Path;

    public IReadOnlyList<string> RemovedPaths => [.. Copies.Where(copy => !copy.IsKept).Select(copy => copy.Path)];

    public void Keep(DuplicateCopyDisplay copy)
    {
        foreach (DuplicateCopyDisplay candidate in Copies)
        {
            candidate.IsKept = ReferenceEquals(candidate, copy);
        }
    }
}
