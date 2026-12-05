namespace Helix.Application.Core.NasSystems;

public sealed record NasIssue(NasIssueKind Kind, NasIssueSeverity Severity, string Subject, double? Value)
{
    public string Key => $"{Kind}:{Subject}";
}
