using Helix.App.Resources.Languages;
using Helix.Application.Abstractions.NasSystems;
using System.Globalization;

namespace Helix.App.Models;

public sealed class NasFanDisplay(NasFan fan)
{
    public string Title { get; } = NasText.FanTitle(fan.Name);

    public string Speed { get; } = fan.Rpm is int rpm
        ? string.Format(CultureInfo.CurrentCulture, AppResources.NasFanRpm, rpm.ToString("N0", CultureInfo.CurrentCulture))
        : "–";

    public bool HasAlert { get; } = fan.HasAlert;
}
