using CommunityToolkit.Mvvm.ComponentModel;
using Helix.Domain.NasSystems;

namespace Helix.App.Models;

public sealed partial class NasSystemOption(NasSystem system) : ObservableObject
{
    public Guid Id { get; } = system.Id;

    public string Name { get; } = system.Name;

    public NasSystem System { get; } = system;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
