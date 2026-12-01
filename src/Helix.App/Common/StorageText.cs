using Helix.App.Resources.Languages;

namespace Helix.App.Common;

internal static class StorageText
{
    public static string FullIn(int days) => days switch
    {
        < 1 => AppResources.StorageFullWithinADay,
        < 60 => string.Format(AppResources.StorageFullInDays, days),
        _ => string.Format(AppResources.StorageFullInMonths, (int)Math.Round(days / 30.0)),
    };
}
