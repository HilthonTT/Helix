using Helix.Application.Core.NasSystems;

namespace Helix.App.Models;

public sealed class NasIssueDisplay(NasIssue issue)
{
    public string Text { get; } = NasText.Issue(issue);

    public bool IsCritical { get; } = issue.Severity == NasIssueSeverity.Critical;
}
