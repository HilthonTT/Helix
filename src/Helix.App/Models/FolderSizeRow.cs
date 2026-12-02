using Helix.Application.Features.Files.Contracts;

namespace Helix.App.Models;

public sealed record FolderSizeRow(string Name, string Size, string Files, double Share, FolderNode? Node)
{
    public bool CanOpen => Node is not null && Node.Children.Count > 0;

    public bool IsLooseFiles => Node is null;
}
