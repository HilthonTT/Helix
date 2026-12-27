using Helix.App.Models;
using Helix.Application.Features.Drives.Contracts;
using Helix.Tui.Models;
using Helix.Tui.Services;
using Terminal.Gui.Drawing;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Helix.Tui.Views;

internal sealed class DiagnosisDialog : Dialog
{
    private readonly Label _text;

    public DiagnosisDialog(HelixSession session, DriveRow drive)
    {
        Title = AppResources.DiagnoseTitle;
        BorderStyle = LineStyle.Rounded;
        ShadowStyle = ShadowStyles.None;
        Width = Dim.Percent(80);
        Height = 20;

        var subtitle = new Label
        {
            X = 1,
            Y = 1,
            Text = string.Format(AppResources.DiagnoseSubtitle, drive.Label, drive.Host),
        };

        _text = new Label
        {
            X = 1,
            Y = 3,
            Width = Dim.Fill(1),
            Height = Dim.Fill(),
            Text = AppResources.DiagnoseRunning,
        };
        _text.TextFormatter.WordWrap = true;

        Add(subtitle, _text);

        this.AddCloseButton();

        Initialized += (_, _) => this.Run(
            session,
            () => session.DiagnoseAsync(drive),
            Show,
            () => _text.Text = AppResources.UnexpectedError);
    }

    private void Show(Result<DriveDiagnosis> result)
    {
        if (result.IsFailure)
        {
            _text.Text = ErrorText.For(result.Error);

            return;
        }

        IEnumerable<string> steps = result.Value.Steps
            .Select(step => new DiagnosticStepDisplay(step))
            .Select(step => $"{Symbol(step)} {step.Title}\n  {step.Message}");

        string verdict = result.Value.HasFailure ? AppResources.DiagnoseProblem : AppResources.DiagnoseHealthy;

        _text.Text = verdict + "\n\n" + string.Join("\n", steps);
    }

    private static string Symbol(DiagnosticStepDisplay step) => step switch
    {
        { IsPassed: true } => "√",
        { IsWarned: true } => "!",
        { IsFailed: true } => "×",
        _ => "–",
    };
}
