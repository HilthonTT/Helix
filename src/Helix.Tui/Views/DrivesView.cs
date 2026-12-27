using Helix.Application.Abstractions.Storage;
using Helix.Domain.DriveGroups;
using Helix.Tui.Models;
using Helix.Tui.Services;
using Helix.Tui.Theming;
using Terminal.Gui.App;
using Terminal.Gui.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using SettingsModel = Helix.Domain.Settings.Settings;

namespace Helix.Tui.Views;

internal sealed class DrivesView : Runnable
{
    private const int StatusColumn = 3;
    private const int StorageColumn = 4;

    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan MeasureInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan LockStep = TimeSpan.FromMilliseconds(50);

    private readonly HelixSession _session;
    private readonly TableView _table;
    private readonly Label _summary;
    private readonly Label _empty;
    private readonly Label _detail;
    private readonly Label _message;

    private readonly Dictionary<Guid, string> _activities = [];
    private readonly Dictionary<Guid, string> _problems = [];

    private IReadOnlyList<DriveRow> _drives = [];
    private IReadOnlyList<VolumeUsage> _volumes = [];

    private object? _timer;
    private DateTime _measuredOnUtc = DateTime.MinValue;
    private string _measuredLetters = string.Empty;
    private int _idleLockMinutes;
    private bool _loading;
    private bool _loadAgain;
    private bool _measuring;
    private bool _locking;
    private bool _showing;
    private Guid? _selected;

    public DrivesView(HelixSession session)
    {
        _session = session;

        var title = new Label { Text = "Helix", X = 1 };
        title.SetScheme(TuiTheme.Colored(TuiTheme.AccentText));

        _summary = new Label { X = Pos.AnchorEnd(), Text = session.Username };
        _summary.SetScheme(TuiTheme.Colored(TuiTheme.Muted));

        _table = new TableView
        {
            Y = 2,
            Width = Dim.Fill(),
            Height = Dim.Fill(4),
            FullRowSelect = true,
            MultiSelect = false,
            CollectionNavigator = null!,
        };

        StyleTable();

        _empty = new Label
        {
            Text = AppResources.NoDrivesTitle + "\n" + AppResources.NoDrivesMessage,
            X = Pos.Center(),
            Y = Pos.Center(),
            TextAlignment = Alignment.Center,
            Visible = false,
        };

        _detail = new Label { X = 1, Y = Pos.AnchorEnd(3), Width = Dim.Fill(1), Height = 1 };
        _detail.SetScheme(TuiTheme.Colored(TuiTheme.Muted));

        _message = new Label { X = 1, Y = Pos.AnchorEnd(2), Width = Dim.Fill(1), Height = 1 };

        var bar = new StatusBar(
        [
            new Shortcut(Key.Enter, $"{AppResources.Connect}/{AppResources.Disconnect}", Toggle),
            new Shortcut(Key.N, AppResources.AddDrive, AddDrive),
            new Shortcut(Key.G, AppResources.DriveGroups, ShowGroups),
            new Shortcut(new Key('?'), AppResources.TuiKeys, ShowKeys),
            new Shortcut(Key.Q, AppResources.TuiQuit, RequestStop),
        ]);

        Add(title, _summary, _table, _empty, _detail, _message, bar);

        _table.KeyDown += OnTableKeyDown;
        _table.Accepting += (_, e) =>
        {
            e.Handled = true;
            Toggle();
        };
        _table.ValueChanged += (_, _) =>
        {
            if (_showing)
            {
                return;
            }

            _selected = Selected?.Id;
            ShowDetail();
        };

        Initialized += (_, _) => Start();
        IsRunningChanged += (_, e) =>
        {
            if (!e.Value && _timer is not null)
            {
                App?.RemoveTimeout(_timer);
                _timer = null;
            }
        };
    }

    public bool SignedOut { get; private set; }

    private DriveRow? Selected =>
        _table.Value?.SelectedCell.Y is int row && row >= 0 && row < _drives.Count ? _drives[row] : null;

    private void Start()
    {
        _table.SetFocus();
        Refresh();

        _timer = App?.AddTimeout(RefreshInterval, () =>
        {
            Refresh();

            return true;
        });
    }

    private void StyleTable()
    {
        TableStyle style = _table.Style;

        style.ShowHorizontalHeaderOverline = false;
        style.ShowHorizontalHeaderUnderline = true;
        style.ShowVerticalCellLines = false;
        style.ShowVerticalHeaderLines = false;
        style.AlwaysShowHeaders = true;
        style.ExpandLastColumn = true;
        style.HeaderScheme = TuiTheme.Header;

        style.GetOrCreateColumnStyle(StatusColumn).ColorGetter = args =>
            args.RowIndex < _drives.Count
                ? TuiTheme.Cell(args.RowScheme, StatusColor(_drives[args.RowIndex]))
                : args.RowScheme;

        style.GetOrCreateColumnStyle(StorageColumn).ColorGetter = args =>
            args.RowIndex < _drives.Count
                ? TuiTheme.Cell(args.RowScheme, StorageColor(_drives[args.RowIndex]))
                : args.RowScheme;
    }

    private static Color StatusColor(DriveRow drive) => drive switch
    {
        { Activity: not null } => TuiTheme.AccentText,
        { Connected: true } => TuiTheme.Success,
        { Problem: not null } => TuiTheme.Danger,
        _ => TuiTheme.Faint,
    };

    private static Color StorageColor(DriveRow drive)
    {
        if (!drive.Connected || drive.Usage is null)
        {
            return TuiTheme.Faint;
        }

        return StorageUsageHelper.FillKey(StorageUsageHelper.Fraction(drive.Usage.UsedBytes, drive.Usage.TotalBytes)) switch
        {
            "Danger" => TuiTheme.Danger,
            "Warning" => TuiTheme.Warning,
            _ => TuiTheme.Muted,
        };
    }

    private void OnTableKeyDown(object? sender, Key key)
    {
        Action? action = key switch
        {
            _ when key == Key.Enter || key == Key.Space => Toggle,
            _ when key == Key.C => () => Connect(Selected),
            _ when key == Key.D => () => Disconnect(Selected),
            _ when key == Key.C.WithShift => ConnectAll,
            _ when key == Key.D.WithShift => DisconnectAll,
            _ when key == Key.N => AddDrive,
            _ when key == Key.Delete => Delete,
            _ when key == Key.I => Diagnose,
            _ when key == Key.O => Open,
            _ when key == Key.W => Wake,
            _ when key == Key.G => ShowGroups,
            _ when key == Key.L => ShowHistory,
            _ when key == Key.R || key == Key.F5 => () => Refresh(measure: true),
            _ when key == Key.X => SignOut,
            _ when key == Key.Q || key == Key.Esc => RequestStop,
            _ when key == new Key('?') || key == Key.F1 => ShowKeys,
            _ => null,
        };

        if (action is null)
        {
            return;
        }

        key.Handled = true;
        action();
    }

    private void Refresh() => Refresh(measure: false);

    private void Refresh(bool measure)
    {
        if (measure)
        {
            _measuredOnUtc = DateTime.MinValue;
        }

        if (_idleLockMinutes > 0 && _session.IdleTime >= TimeSpan.FromMinutes(_idleLockMinutes))
        {
            Lock();

            return;
        }

        if (_loading)
        {
            _loadAgain = true;

            return;
        }

        _loading = true;

        this.Run(
            _session,
            async () => (Drives: await _session.GetDrivesAsync(), Settings: await _session.GetSettingsAsync()),
            loaded => FinishRefresh(loaded.Drives, loaded.Settings),
            () => _loading = false);
    }

    private void FinishRefresh(Result<IReadOnlyList<DriveRow>> drives, Result<SettingsModel> settings)
    {
        _loading = false;

        if (settings.IsSuccess)
        {
            _idleLockMinutes = settings.Value.IdleLockMinutes;
        }

        if (drives.IsFailure)
        {
            Say(false, ErrorText.For(drives.Error));
        }
        else
        {
            _drives = drives.Value;

            foreach (DriveRow drive in _drives.Where(d => d.Connected))
            {
                _problems.Remove(drive.Id);
            }

            ShowDrives();
            Measure();
        }

        if (_loadAgain)
        {
            _loadAgain = false;
            Refresh();
        }
    }

    private void Measure()
    {
        string[] letters = [.. _drives.Where(d => d.Connected).Select(d => d.Letter)];
        string key = string.Concat(letters);

        if (_measuring || (key == _measuredLetters && DateTime.UtcNow - _measuredOnUtc < MeasureInterval))
        {
            return;
        }

        if (letters.Length == 0)
        {
            _volumes = [];
            _measuredLetters = key;

            return;
        }

        _measuring = true;

        this.Run(
            _session,
            () => _session.MeasureAsync(letters),
            volumes =>
            {
                _measuring = false;
                _measuredOnUtc = DateTime.UtcNow;
                _measuredLetters = key;
                _volumes = volumes;
                ShowDrives();
            },
            () => _measuring = false);
    }

    private void ShowDrives()
    {
        _showing = true;

        _drives =
        [
            .. _drives.Select(drive => drive with
            {
                Activity = _activities.GetValueOrDefault(drive.Id),
                Problem = _problems.GetValueOrDefault(drive.Id),
                Usage = _volumes.FirstOrDefault(v => v.Letters.Contains(drive.Letter, StringComparer.OrdinalIgnoreCase)),
            }),
        ];

        _table.Table = new EnumerableTableSource<DriveRow>(_drives, new Dictionary<string, Func<DriveRow, object>>
        {
            [AppResources.LetterColumn] = drive => $" {drive.Letter}:",
            [AppResources.Name] = drive => drive.Name,
            [AppResources.NasHost] = drive => drive.Host,
            [AppResources.Status] = drive => drive.Status,
            [AppResources.Storage] = drive => drive.Storage,
        });

        int index = _drives.ToList().FindIndex(drive => drive.Id == _selected);

        if (_drives.Count > 0)
        {
            _table.SetSelection(0, Math.Max(0, index), extendExistingSelection: false);
        }

        _showing = false;
        _selected = Selected?.Id;

        _table.Visible = _drives.Count > 0;
        _empty.Visible = _drives.Count == 0;

        int connected = _drives.Count(drive => drive.Connected);

        _summary.Text = $"{string.Format(AppResources.LinkStatus, connected, _drives.Count)}  {_session.Username} ";

        ShowDetail();
        SetNeedsDraw();
    }

    private void ShowDetail() => _detail.Text = Selected?.Detail ?? string.Empty;

    private void Say(bool good, string text)
    {
        _message.SetScheme(TuiTheme.Colored(good ? TuiTheme.Success : TuiTheme.Danger));
        _message.Text = text.ReplaceLineEndings(" ");
    }

    private void Toggle()
    {
        if (Selected is { Connected: true } connected)
        {
            Disconnect(connected);
        }
        else
        {
            Connect(Selected);
        }
    }

    private void Connect(DriveRow? drive)
    {
        if (drive is null || drive.Connected)
        {
            return;
        }

        Act([drive], AppResources.Connecting, () => _session.ConnectAsync(drive), remember: true);
    }

    private void Disconnect(DriveRow? drive)
    {
        if (drive is null || !drive.Connected || _activities.ContainsKey(drive.Id))
        {
            return;
        }

        ConfirmDisconnect([drive], onlyWhenInUse: true, () =>
            Act([drive], AppResources.Disconnecting, () => _session.DisconnectAsync(drive)));
    }

    private void ConnectAll() =>
        Act([.. _drives.Where(d => !d.Connected)], AppResources.Connecting, _session.ConnectAllAsync);

    private void DisconnectAll()
    {
        DriveRow[] connected = [.. _drives.Where(d => d.Connected)];

        ConfirmDisconnect(connected, onlyWhenInUse: false, () =>
            Act(connected, AppResources.Disconnecting, _session.DisconnectAllAsync));
    }

    private void ConfirmDisconnect(IReadOnlyList<DriveRow> drives, bool onlyWhenInUse, Action disconnect)
    {
        if (drives.Count == 0)
        {
            return;
        }

        this.Run(
            _session,
            () => Task.FromResult(_session.InUse(drives.Select(drive => drive.Letter))),
            inUse =>
            {
                if (inUse.Count == 0 && onlyWhenInUse)
                {
                    disconnect();

                    return;
                }

                string message = drives.Count == 1
                    ? AppResources.DisconnectConfirmOne
                    : string.Format(AppResources.DisconnectConfirmMany, drives.Count);

                if (inUse.Count > 0)
                {
                    message += "\n\n" + string.Format(AppResources.DisconnectInUse, string.Join(", ", inUse));
                }

                if (Ask(AppResources.DisconnectConfirmTitle, message, AppResources.Disconnect))
                {
                    disconnect();
                }
            },
            () => Say(false, AppResources.UnexpectedError));
    }

    private void Act(IReadOnlyList<DriveRow> drives, string activity, Func<Task<ActionOutcome>> action, bool remember = false)
    {
        if (drives.Count == 0 || drives.Any(drive => _activities.ContainsKey(drive.Id)))
        {
            return;
        }

        foreach (DriveRow drive in drives)
        {
            _activities[drive.Id] = activity;
            _problems.Remove(drive.Id);
        }

        _message.Text = string.Empty;
        ShowDrives();

        void Finish(ActionOutcome outcome)
        {
            foreach (DriveRow drive in drives)
            {
                _activities.Remove(drive.Id);
            }

            if (remember && !outcome.Succeeded)
            {
                _problems[drives[0].Id] = outcome.Message;
            }

            ShowDrives();
            Refresh();

            if (!remember || outcome.Succeeded || Selected?.Id != drives[0].Id)
            {
                Say(outcome.Succeeded, remember && !outcome.Succeeded ? $"{drives[0].Letter}: {outcome.Message}" : outcome.Message);
            }
        }

        this.Run(_session, action, Finish, () => Finish(new ActionOutcome(false, AppResources.UnexpectedError)));
    }

    private void Delete()
    {
        if (Selected is not { Activity: null } drive ||
            !Ask(AppResources.DeleteDrive, string.Format(AppResources.DeleteDriveConfirm, drive.Name), AppResources.Delete))
        {
            return;
        }

        Act([drive], AppResources.Disconnecting, () => _session.DeleteAsync(drive));
    }

    private void Wake()
    {
        if (Selected is not { } drive)
        {
            return;
        }

        this.Run(
            _session,
            () => _session.WakeAsync(drive),
            outcome => Say(outcome.Succeeded, outcome.Message),
            () => Say(false, AppResources.UnexpectedError));
    }

    private void Open()
    {
        if (Selected is not { Connected: true } drive)
        {
            return;
        }

        this.Run(
            _session,
            () => Task.FromResult(_session.Open(drive)),
            outcome => Say(outcome.Succeeded, outcome.Message),
            () => Say(false, AppResources.UnexpectedError));
    }

    private void AddDrive()
    {
        using var dialog = new AddDriveDialog(_session);

        App?.Run(dialog);

        if (dialog.Added is { } outcome)
        {
            Say(outcome.Succeeded, outcome.Message);
            Refresh();
        }
    }

    private void Diagnose()
    {
        if (Selected is not { } drive)
        {
            return;
        }

        using var dialog = new DiagnosisDialog(_session, drive);

        App?.Run(dialog);
    }

    private void ShowHistory()
    {
        using var dialog = new HistoryDialog(_session);

        App?.Run(dialog);
    }

    private void ShowGroups()
    {
        using var dialog = new GroupsDialog(_session);

        App?.Run(dialog);

        if (dialog.Chosen is not { } group)
        {
            return;
        }

        DriveRow[] members = [.. _drives.Where(drive => group.DriveIds.Contains(drive.Id) && drive.Connected == dialog.Disconnects)];

        if (dialog.Disconnects)
        {
            ConfirmDisconnect(members, onlyWhenInUse: false, () => ChangeGroup(group, members, disconnect: true));
        }
        else
        {
            ChangeGroup(group, members, disconnect: false);
        }
    }

    private void ChangeGroup(DriveGroup group, IReadOnlyList<DriveRow> members, bool disconnect) => Act(
        members,
        disconnect ? AppResources.Disconnecting : AppResources.Connecting,
        () => _session.ChangeGroupAsync(group, disconnect));

    private void ShowKeys()
    {
        using var dialog = new KeysDialog();

        App?.Run(dialog);
    }

    private bool Ask(string title, string message, string confirm) =>
        App is not null && !_locking && MessageBox.Query(App, title, message, confirm, AppResources.Cancel) == 0 && !_locking;

    private void SignOut()
    {
        SignedOut = true;
        RequestStop();
    }

    private void Lock()
    {
        _locking = true;
        SignedOut = true;

        if (App is not { } app)
        {
            return;
        }

        if (app.TopRunnableView != this)
        {
            app.AddTimeout(LockStep, () =>
            {
                Lock();

                return false;
            });
        }

        app.RequestStop();
    }
}
