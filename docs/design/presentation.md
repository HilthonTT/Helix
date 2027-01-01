# Presentation layer

Design rationale moved out of CLAUDE.md. Read before changing this area; update it when the reasoning changes.

## Closing the window

`Settings.CloseToTray` decides what the title bar's close button means: hide to the tray,
or quit. On, because everything Helix does unattended — reconnecting a dropped share,
warning about a full pool, locking itself — stops the moment the process does, and a NAS
tool that only works while its window is open is a NAS tool that does not work. Off is
for the user who wants the button to mean what it says.

`Settings.NotifyOnMinimizeToTray` is whether the tray says so when the window is put away
there, once per session, and covers the auto-minimize countdown as well as the close
button — both go through `TrayIconService.NotifyHiddenToTray`. On, because a window that
vanishes from the taskbar unexplained reads as a crash.

Both are cached in `TrayIconService` and read from there synchronously, because the
window's `Closing` handler is a WinUI event that has to decide before it returns and
cannot await a query. The cache is filled per sign-in and refreshed on
`SettingsChangedMessage`, which `SettingsDisplay` sends after any accepted write — a
cache that only refilled at sign-in would be a switch that did nothing until the next
one. A failed read leaves the last known values rather than reverting to the defaults.

Neither switch is offered on macOS, although the menu bar icon is: `SettingsViewModel
.SupportsTray` is `ITrayIcon.IsSupported` **and** Windows, because both switches are about
hiding the window, and Catalyst has no public way to hide one — the rows would be shown
and ignored. `BaseViewModel.MinimizeApp` carries the same guard, or the countdown would
announce "still running in the tray" over a window that never moved.

The menu also rebuilds on `CheckDrivesStatusMessage`. A connect from the window holds a
suppression, so the monitor never reports it, and the tray kept offering "Connect Z:" for a
drive the row had just mounted — and `ToggleDriveAsync`, which reads the live state, then
*disconnected* it under that label. Rebuilds run at the same time as each other, and one that waits
out a host lookup can finish after a newer one, so each takes a number and one that is older than
the menu already shown is dropped.

Every tray-menu action reports its failure through the balloon (`TrayIconService.Report`)
and a warning in the log; the tray is used while the window is away, so there is no banner
to land on, and a "connect all" with a wrong password used to produce nothing at all. The
dashboard's "disconnect all" reads its result too — connect-all always did. At logon Helix
can be up before the taskbar is, and the shell refuses the icon; `WindowsTrayIcon.Show`
now adds the icon whenever it is missing and the service retries `Show` every ten seconds
for three minutes, because the earlier "no tray" verdict left an icon with an empty menu
and a close button that quit.

A message loop that ends signals `_ready` inside the same lock `Show` resets it under. Signalled
after the lock, a quick Hide-then-Show let the old loop's signal land after the new `Reset`:
`Show` stopped waiting before the new window existed, skipped `AddIcon` and returned false,
so the service reported no tray while the new loop put the icon up on its own.


## Helix.App (presentation)

Standard MAUI layout, feature-foldered inside `Views/` and `ViewModels/`:

```
App.xaml, AppShell.xaml, MauiProgram.cs, GlobalUsings.cs
Behaviors/     attached behaviors used from XAML
Common/        ScopedHandler, PageNames, PresentationAssembly, StorageUsageHelper, WindowSizing,
               MainWindow, DrivePlatform, AppLog
Controls/      custom controls and layouts (NavItem, ChartView, HorizontalWrapLayout,
               NotificationHost, NumberField)
Converters/    IValueConverter implementations
Extensions/    DependencyInjection (AddPresensation)
Icons/         IconFont glyph constants
Localization/  LocalizationResourceManager, TranslateExtension, CultureSwitcher
Messaging/     CommunityToolkit.Mvvm messages, by feature
               Auditlogs/, DriveGroups/, Drives/, Navigation/, Notifications/,
               Schedules/, Settings/, Storage/, Updates/, Users/
Models/        observable display models bound by the views
Platforms/     MAUI platform heads
Resources/     AppIcon, Fonts, Images, Languages, Splash, Styles
Services/      DriveWatchdog, TrayIconService, StorageAlertService, ScheduleService,
               IdleLockService, HotkeyService, CommandListener, EstateStatus, ModalHost,
               PassphrasePromptService, Notifier
Theming/       ThemeChoice, ThemePalette, ThemePalettes, ThemeSwitcher
ViewModels/    BaseViewModel + Auditlogs/, Drives/, Insights/, Settings/, Users/
Views/         pages, modals and item templates: Auditlogs/, Drives/, Insights/, Settings/, Users/
```

A view and its viewmodel sit in the same feature folder under their respective roots — `Views/Drives/HomePage.xaml` pairs with `ViewModels/Drives/HomeViewModel.cs`.

`GlobalUsings.cs` imports `Helix.App.Common` and `Helix.App.Localization` alongside the SharedKernel namespaces, so `ScopedHandler`, `PageNames` and `LocalizationResourceManager` need no per-file using.

## What the sidebar carries

The flyout's flexible row was empty, and four things live in it now, each because the app
already knew something it had no way to say from anywhere but the dashboard.

**The groups** are listed and connectable from the sidebar. `TrayIconService` already
renders the same set as a menu, so this is that list with the window up — the dashboard
strip is where a group is *managed*, the sidebar is where one is *used* from whatever page
the user happens to be on. Both rows go through `Common/DriveGroupActions`, which is the
whole of what surrounds `ConnectDriveGroup` — the busy flag, the connectivity refresh, the
per-drive notification, the failure banner — so the strip and the sidebar cannot drift.

**The overview** — connected count, storage total, a low-space warning — is held by
`Services/EstateStatus`, a singleton, for the length of the session. The dashboard's own
tiles compute the same numbers off `HomeViewModel`'s master list, and those die with the
page: navigating to the settings or the audit log left the user with no sight of the NAS at
all. Refreshes are driven by the messages that mean the estate changed
(`CheckDrivesStatusMessage`, `DrivesCreatedMessage`, `DriveDeletedMessage`) rather than by a
timer, they are serialized, and one arriving mid-probe is *remembered rather than dropped* —
a "connect all" raises one per drive and the reading taken before the last of them mounted
would otherwise be what stayed on screen. The low-space light is not a probe of its own: it
is `StorageAlertService`'s own 15-minute check, published as `StorageAlertsChangedMessage`,
because a second sweep of the shares for the same answer is exactly what `GetStorageAlerts`
exists to avoid.

**The update badge** is the result of one check per signed-in session, run from
`AppShell.BeginSession`. It is only ever a badge: tapping it navigates to the settings page
and sends `ShowUpdatesMessage`, which runs the check-download-install flow that page already
owns, rather than carrying a second copy of it. `SettingsViewModel` sends
`UpdateCheckedMessage` back after any check it runs, so a badge cannot outlive a check the
user ran themselves. While an install is downloading, the badge shows the same status line the settings page
does, with a progress bar under it: `SettingsViewModel` sends `UpdateProgressMessage` whenever
`UpdateStatus` changes, so the progress stays in view after the user navigates away from the
page that started it. An empty status puts the badge back to "Update available". A check that cannot reach GitHub is logged and nothing is shown — the
user did not ask for it.

**Lock** sits beside Logout, both as icon buttons on the account card at the foot of the
sidebar. They were two full-width rows of their own, and with the overview and the update
badge below the groups that left the group list a sliver: two groups did not fit. `IdleLockService.LockNowAsync` is deliberately independent of
the idle poller: the lock is offered whether or not the platform can report idle time, and
whether or not `IdleLockMinutes` is set to never lock on its own. Before it, the only way to
lock was to wait out the timer, and the alternative — signing out — stops the watchdog, the
tray and the storage alerts, which is precisely what locking does not.

`AppShell.BeginSession` and `EndSession` bracket all four, driven from `OnNavigated`. The
sign-in pages end the session; **`LockPage` does not**, for the same reason the watchdog
keeps running behind it — the session is live, the drives are mounted, and only the screen
is covered.

Everything the flyout binds must be **public**, including `EstateStatus` and
`DriveGroupDisplay`. XamlC will not resolve an internal member for a compiled binding on a
public host type; it degrades to `XC0045` and a binding that silently does nothing.

## The auto-minimize countdown

`ICountdownService` is paused by `HomePage.OnDisappearing` and picked back up by
`InitializeCountdownAsync` in `OnAppearing`. The dashboard is the only page that shows the
countdown and the only one that can call it off, so a countdown left running while the user
reads the settings page minimizes the window out from under them.

Settings are re-read on every resume rather than on first start, so auto-minimize switched
off — or its timer changed — while the user was away is honoured the moment they come back:
off clears the countdown outright, a changed `TimerCount` restarts rather than resuming a
stale count. A countdown the user **cancelled**, or one that already fired and minimized,
is not auto-resumed; it comes back showing its "Continue" affordance, which is what
cancelling meant. A return to the dashboard while the first `OnAppearing` is still starting
the session's services is remembered and the countdown resumed once that finishes, since the
re-entrant call returns early and the pause from leaving would otherwise stand.

`System.Timers.Timer` can raise an `Elapsed` that was already queued when `Stop` was called.
`CountdownService` ignores a tick that arrives while the timer is off: without that, leaving
the dashboard on the last second paused the countdown and then let it finish anyway, and the
window minimized from under the settings page — the thing the pause exists to prevent. The
check, the decrement and stopping at zero happen under one lock that `Start`, `Stop`, `Reset`
and `Resume` share, so a tick already past the check when the user cancels cannot still finish
the countdown. The events are raised after the lock is released.

## What the dashboard gives room to

**Dashboard** and **Drives** are two items in the sidebar and one page: both show `HomePage`, which
draws either the overview or the list. They were tabs under the dashboard's header, and the drive list,
the thing most people open Helix for, was a second click away behind a name that did not mention it.
It stays one page because both bind to the one `HomeViewModel`; two pages would load the drives twice.
The sidebar sends `ShowHomeSectionMessage`, the page answers with `HomeSectionChangedMessage` so the right
item is highlighted, and the choice is remembered in MAUI `Preferences` (`Dashboard.Tab`). Ctrl+F switches
to Drives before it focuses the search box, since the box only exists there. The overview's properties
live in `HomeViewModel.Overview.cs` and its view in `Views/Drives/DashboardOverview`.

The overview is one three-column grid of Helix's own cards and tokens, two rows deep:

- **Drives**: a connectivity donut, the connected / needs attention / disconnected /
  dropped-this-week lines beside it, and the reliability figures (drops, recoveries, failed reconnects over
  `GetEstateReliability.WindowDays`) under a rule;
- **Storage by volume**: the same shape, with a legend per volume and used / free / capacity
  under the rule, where the forecast also sits. Each legend row has a bar for how full that volume is,
  which the donut cannot show: its arcs compare the volumes with each other;
- **Recent events**: the newest six audit rows with a colored swatch and a relative time;
- **Connection activity**, two columns wide: a stacked bar per day for the past
  `GetActivityTrend.DefaultDays` days (dropped, reconnected, reconnect failed, drive changes);
- **NAS health** counts above **Drops by drive**, sharing the third column. Each drive's drops are a bar
  against the longest one, so the one that stands out is seen before any number is read;
- below the grid, the NAS host cards (`Views/NasSystems/NasHealthCard`, see `nas-monitor.md`).

It used to be four rows, following Synology Active Insight: status lists, then stat tiles, then
donuts, then the chart. The connected count appeared in a list and again in a donut, the
storage total in tiles and again in a donut, and the chart was below the fold. Each subject now
has one card. The footers of the two donut cards have a fixed-height heading so their rules line
up.

**Zero is never colored.** The counts are `Controls/StatusLine`, which paints its icon and
number `TextFaint` at zero and the status color only above it, and the drop and failure figures
fall back to `Text`. "Failed reconnects 0" in red read as a fault on a healthy estate. The icon
column is a fixed 16px because the glyphs differ in width and the labels did not line up.

**Red means a fault.** The donut and the lines split the drives that are down in two.
`DriveDisplay.NeedsAttention` (dropped, refused, unreachable) is red; a drive that was put down on
purpose, was never tried or is away from its home network is grey. Both used to be red, so an
estate nobody had connected yet looked like an outage.

**The cards follow the width.** `DashboardOverview` places its five cards from code: three columns
from 900, two from 600, one below that. It measures the card grid and not the window, and it only
moves anything when the column count changes. Below 600 the header's buttons go under the title
(`HomePage.ArrangeHeader`); beside it they squeezed the title to one letter per line.

With no NAS, the NAS health card shows the hint instead of four zeros, and `NasHealthCard` hides
itself: it repeated the same title and hint further down the page.

The scrolling area runs through the page padding to the window's edge (a negative right and
bottom margin, given back as padding inside), here and on the settings page. The cards then
share the header's right edge, the scrollbar sits in the gutter, and the content is not cut off
24px above the bottom of the window.

The estate numbers (counts, volumes) come from `RefreshEstateAsync`, the same single snapshot
the drive list uses (`lists.md`), so the overview and the list never disagree. The audit-backed
figures (reliability, trend, recent events) are read by `FetchOverviewAsync`, three handlers in
one `Task.Run`, throttled to once per 15 s after an estate refresh and forced when the page
appears or a drive is added or deleted. An estate refresh skips them while the Drives section is showing;
switching to the overview asks again. A volume that measured nothing reads `–`, never `0 B`.

While the overview is showing and there are drives, the header carries a **Connect all** chip
beside Add Drive (the same `ConnectDrivesCommand` as the chip on the drive card), so the most
common action is one click from where the app opens. It hides on the Drives section, where the
card's own chip is in view, and while there are no drives.

Tabs and other one-of-many switches (Files sections, Insights ranges) are
`Segment` borders with a `SegmentLabel`, **not** `Button`s. `ButtonSecondary`'s PointerOver
state paints `SurfaceHover` and its Pressed state scales to 0.98, and both outrank the
`DataTrigger` that paints the selected segment: the segment you just clicked kept
its hover color and only changed once the pointer left, a lag no other page had. A segment
deliberately has no `Hover.Background` either, because that behavior restores the color it saw
on pointer-enter, which would undo a selection made while hovering. The selected segment is an
accent outline over `AccentWashBrush` with accent text, like the sidebar's selected page, and not
solid accent: a filled tab looked the same as **Add Drive**, and the page's one primary action
had to compete with it. `SegmentTemplate` on the settings page matches it. Each segment also sets
`Tap.Selected`, so a screen reader hears which one is chosen (see **Tappable borders**).

The Drives section is the drive-group strip and the drive card at full width. It no longer carries
the connection and storage stat cards or the right-hand donut column: they are on the
overview, and the list — what that section is for — gets the whole width.

Import and export are icon buttons beside **Add Drive** rather than buttons of equal weight:
they are used once per machine, and they are also in the menu bar with Ctrl+I and Ctrl+E. The
search box and the connect/disconnect-all chips are hidden while there are no drives, since
there is nothing for them to act on and the empty state's own buttons are the way forward. The
row actions are borderless icons that take a hover background; the delete icon is muted rather
than red on every row, since it opens a confirmation sheet anyway and a column of red bins read
as an error state.

The auto-minimize countdown is a chip in the page header, present only while something is
counting (`BaseViewModel.ShowCountdown`), carrying cancel and resume. It used to be a stat
card level with the estate's numbers — app chrome given the weight of the facts the page
exists to report, shown even to users who have auto-minimize switched off.

`CountdownDisplay` renders it as `m:ss`. It was `$"{SecondsRemaining} seconds"` — English
in an app translated into five languages, and "1 seconds" on the way past. Digits and a
colon are the same in every locale, and the chip's icon and tooltip carry the meaning.

The drive row's second line is the **host and** the last-connected stamp. A name is
whatever the user called it, so two drives on two different NASes were told apart only by
that; the address is the thing they actually differ by.

## The settings page layout

Account and Preferences are a segmented tab bar above the content, not a 300px card of two
entries beside it. The preferences are four cards — startup and window, appearance, timers and
limits, maintenance — instead of one column of thirteen rows, and the content stops at 920px so
a switch is not a screen's width away from the sentence describing it.

The update badge in the sidebar sends `ShowUpdatesMessage`, and `SettingsViewModel` now switches
to the Preferences tab before it runs the check. The page opens on Account, so the update's
progress line used to be written to a tab nobody was looking at. The section values are
`account` and `preferences`, matching `SettingsViewModel`'s constants.

## Numbers in the settings page

The four numeric preferences bind to `Controls/NumberField` rather than a bare `Entry`,
and it is the answer to three separate problems with what was there.

The **unit** lived in the row's title — "Timer count in seconds" — so the box was a number
with no dimension, and the retention and idle-lock rows never said what they counted at
all. **Zero means something** in three of the four — keep every audit log, never warn about
space, never lock — and nothing on screen said so; `OffText` replaces the unit with that
meaning the moment the value reaches zero. And the **bounds were only enforced after the
write**: the handler rejected the value and the row rolled back, which is a failure banner
for something the control could simply not have allowed. The low-space ceiling is bound
from `Settings.MaximumStorageAlertThresholdPercent` rather than written into the page, so
the two cannot drift. `UpdateSettings` still validates — this is a keyboard, not a trust
boundary.
`UpdateSettings` touches the startup and desktop shortcuts **only when their switch
moved**: rewriting both on every save meant a Startup folder that had become unwritable
failed the timer, the retention and the language with an error about a shortcut nobody
had touched. Language has a rollback like every other setting, switching the culture
back, since the page had already switched it before the write. The language picked on the
register page is the account's from the start: `RegisterUser` writes it into the settings row,
because `GetSettings` would otherwise create that row in English on the first sign-in and
switch the UI back.

The typed value is committed on Enter or on leaving the field, never per keystroke.
The `−`/`+` step is per field: the countdown moves by one second, because a user tuning it
wants 12 rather than 10 or 15; days, percent and minutes move by a stride.
A tap on `−`/`+` takes no focus, so `NumberField.Nudge` commits whatever is typed before it
steps — otherwise a number typed and not yet committed would be overwritten by a step from the
old value. Text is parsed as a `long`, so a number past `int`'s range clamps to the maximum
rather than being refused.
`SettingsDisplay` debounces these by 500ms precisely because "9" on the way to "90" used to
be saved and acted on; committing whole values means there is no such intermediate, and the
timer stays as a backstop rather than as the thing standing between the user and a wrong
setting.

Every write sends the whole settings row, and `SettingsDisplay` fills the four numbers and the
language from what was **last persisted**, not from what the fields currently show. A number
still inside its debounce used to ride along on whichever switch was flipped next: it was saved
without its own confirmation or its `_persisted` baseline moving, and if it was the one the
handler refused, the switch rolled back with an error about a field the user had not finished
typing in.

The settings page builds a fresh `SettingsDisplay` every time it appears, so
`LoadSettingsAsync` first **flushes** the old one (`FlushAsync`): a debounce still running
is saved at once and any save already queued is awaited. Without it a value committed just
before leaving the page was read back stale, saved a moment later by the discarded
instance, and then overwritten by the next switch the user flipped.

Only these four confirm themselves, through `Notifier`. A switch is its own confirmation —
it is sitting there in its new position — but a number typed into a box looks identical
whether it was stored or thrown away, and the write lands well after the keystroke that
caused it.

## Global shortcuts

`Settings.GlobalHotkeys` turns on **Ctrl+Alt+Shift+C** (connect every drive) and
**Ctrl+Alt+Shift+D** (disconnect every drive) from any application, through the SharpHook
hook `MauiProgram` already runs. Off by default: a system-wide chord is something a user
should ask for, not discover. Three modifiers because Ctrl+Alt is AltGr on the European
layouts Helix is translated for, and AltGr+C and AltGr+D type characters there. The hook
does not swallow keys, so another application bound to the same chord still gets it.

`HotkeyService` answers only while a session is live and **not while the idle lock is up** —
the lock exists to stop someone at an unattended keyboard, and "disconnect every drive" is
exactly what it should stop. Like the tray's own "disconnect all" it does not confirm: the
point is that the window is not in front. The outcome goes to the tray balloon when the icon
is up and the balloon was accepted, and to the banner otherwise (see `platform.md`), and a repeat while one is running is ignored rather than
queued, since a held key auto-repeats.

## The command line

`Helix.App.exe --connect-all`, `--disconnect-all`, `--connect <drive>`, `--disconnect <drive>`,
`--connect-group <name>`, `--disconnect-group <name>`, `--wake <drive>`, `--status`, `--show`,
`--quit`, `--help`. A drive is named by letter (`Z`, `Z:`) or by name; a name two drives share
is refused with their letters rather than guessed at. Task Scheduler, a backup job's pre-script
and a Stream Deck button are what this is for.

It drives the **running** instance, and only that. The second process that `MauiProgram`'s
single-instance mutex already turned away now carries its arguments to the first over a named
pipe (`CommandListener`, `Helix.App.Command.<session id>`, `PipeOptions.CurrentUserOnly` on
both ends) and prints the one-line answer. There is no cold path: a command given with no Helix
running says so and exits 1, because every drive's credentials are behind the account password
and nothing without a signed-in session can mount anything. For the same reason a command is
refused while signed out and while the **idle lock** is up — the lock stops an unattended
keyboard, and a script is one. `--help` and a mistyped flag are answered by the client itself,
so a typo is not reported as "Helix is not running".

The pipe **replaced** the `EventWaitHandle` a second launch used to set. An event carries no
payload, and two mechanisms for "a second copy started" is one too many; a bare launch is now
`--show` over the same pipe, which restores a window hidden to the tray the way the event did.
Each connection is answered on its own task. The listener used to take one at a time, so a
`--connect-all` waiting out a mount timeout left the next client — a second launch's `--show`
included — to time out and report "did not answer". A request that throws is still answered,
with a failure, and `--quit` writes its reply before it exits rather than racing it.
The client still calls `ShowWindow`/`SetForegroundWindow` on the other's visible window itself,
and grants it `AllowSetForegroundWindow` first — the freshly launched process is the one
Windows lets take the foreground, not the one sitting in the tray.

Every command is also a **`helix://` link** (`helix://connect/Z`, `helix://connect-group/Office`,
`helix://disconnect-all`), parsed by `CommandRequest.FromUri` into the same request with
`FromLink` set, and that flag rides the pipe as a third field. On Windows `Common/UrlScheme`
writes `HKCU\Software\Classes\helix` at every start, so the scheme follows the install across
an update's folder swap; a link then launches a second process like any other command and is
forwarded. On macOS the scheme is in `Info.plist` and the link arrives in the running process
through the scene lifecycle, straight to `CommandListener.RunLinkAsync` — which is how links give
the Mac the command line it otherwise cannot have. Since the Catalyst 27 SDK the app runs on UIKit
scenes (see `build-and-architecture.md`), and UIKit then delivers URLs to the scene, never to the
app delegate's `OpenUrl`: `SceneOpenUrl` while a window is connected, and the connection options of
`SceneWillConnect` when the link itself brings a window up. `MauiProgram.RunLinks` handles both,
since dropping either would silently lose links.

A link is not a command typed at a console, and three things follow. It is answered through the
**tray balloon or the banner**, in the user's language, since there is nobody reading stdout. A
link opened with Helix closed **starts Helix** and drops the request, rather than failing at a
user who just clicked something. And because any web page can ask a browser to open one, a link
that **disconnects or quits** brings the window forward and asks first (`NeedsConfirmation`);
the flags never ask, since a local script already runs as the user. Connecting, waking and the
status are harmless enough to run unasked. Control characters are stripped from a link's target
so a crafted one cannot forge the pipe's field separators. Whatever a link's target puts into
its answer (an unknown verb, a drive or group that does not exist) is cut to 32 characters
(`CommandListener.Echo`) before it reaches the balloon, so a web page cannot write a
sentence of its choosing into a notification that carries Helix's name — and the same cut
applies to the disconnect confirmation, which is a modal with Helix's own title and more
convincing than a balloon. A failed link is answered through `ErrorText.For`, like any other
result shown to a user; only the command line gets `Error.Description`.

The answer goes to the parent console through `AttachConsole`, success on stdout and failure
on stderr, and the exit code is 0 or 1. Helix is a GUI executable, so **PowerShell and cmd do
not wait for it** unless asked: `Start-Process -Wait -PassThru`, `start /wait`, or piping the
output. The replies are English, like every other CLI on the machine, while the Wake NAS banner
and everything else a window shows stay in `AppResources`. Windows only: Mac Catalyst has no
single-instance mutex, and a second `open` of a running `.app` does not forward its arguments.

## The tray's folder menu

The tray menu carries **Open folder**, a submenu of the drives that are mounted from their
share. `TrayMenuItem.Children` is what makes a submenu; `WindowsTrayIcon` numbers every leaf
of the tree in one sequence as it builds the popup, so a selection still maps back to one
item id. Only mounted drives are listed — a folder that is not there is not a menu item.

## A focused field

The `Field` border is the field; the `Entry` inside it has no chrome. WinUI draws its own on focus all the same: a second
box with an underline in the system's accent, inside ours. `Platforms/Windows/App.xaml` overrides those
resources (setting them on the control from `ModifyEntry` throws, since it is already live), and
`Behaviors/FieldFocus`, set by the `Entry` style, paints the border around it in `Accent` instead, on both heads.

## The command protocol is shared

`CommandRequest` and `CommandVerb` (`Helix.Application/Core/CommandLine`) are what a command is, and
`CommandPipe` (`Helix.Infrastructure/CommandLine`) is how it travels: the pipe and mutex names, the
success and failure prefixes and the client. They used to be one class in the app. The terminal
interface (`tui.md`) is a second client, and two copies of a protocol drift apart. `CommandListener`, the server, stays
in the app. A request can carry the **user id** of the account it was made for; the listener refuses it when somebody else is
signed in, because a drive letter names a different drive in each account. The flags and links send none.

## A sheet that is busy cannot be dismissed

`ModalHost.CanDismiss` lets a sheet refuse Escape and a click outside. The recovery-key sheet uses it while
the key is being created: the key is shown once, and closing the sheet at that moment stored a key nobody had seen.

## Platform-specific presentation code

The XAML, viewmodels, converters and behaviours are shared verbatim; only these carry an
`#if`, and each has a working macOS path or a deliberate no-op:

- `MauiProgram` — the WinUI lifecycle hook, the `EntryHandler` chrome tweak and the link
  scheme registration are `#if WINDOWS`; the scene hooks that deliver a link are
  `#if MACCATALYST`. The `CheckBoxHandler` mapping is `#if WINDOWS` too: WinUI's `CheckBox`
  reserves a 120 px minimum width for its own content, so in the `Auto,*` rows of the groups,
  adopt and add-drive sheets every label sat a hand's width away from its box. The mapping
  zeroes `MinWidth` and `Padding`; the Catalyst checkbox is already compact, so macOS needs
  nothing. The SharpHook startup is not: as of SharpHook 8 the package ships a Mac
  Catalyst assembly and the libuiohook natives for it, so the global hook runs on both
  heads.
- `Common/SecretClipboard` — copies the recovery key. On Windows it keeps the text out of the
  clipboard history and cloud sync; on macOS off Universal Clipboard (see `security.md`).
- `App.CreateWindow` — Catalyst sizes its window here from `Common/WindowSizing`, the
  same rule the Windows lifecycle event applies through `AppWindow`. Change the rule in
  one place and both heads follow. The rule only knows the work area's size, so the Windows
  hook in `MauiProgram` adds the work area's origin to the position it returns: the work area
  is not at the origin on a secondary monitor, or with the taskbar docked at the top or left.
- `Common/MainWindow` — hides, minimizes and restores the app window; Windows only,
  except `Restore`, which on macOS activates the app (`NSApplication
  activateIgnoringOtherApps:`) so the menu bar's Open item brings Helix forward. Mac
  Catalyst exposes no public API for hiding a window scene, so `BaseViewModel.MinimizeApp`
  runs its countdown and then does nothing on macOS rather than reaching for a private
  selector. On Windows it hides to the tray while `TrayIconService` is running, because
  the icon is then the way back, and falls back to a plain minimize when it is not. The
  title bar close button follows the same rule: `MauiProgram.OnWindowClosing` cancels the
  close and hides to the tray while the icon is up, and lets the window close when it is
  not, so the app is never hidden with no way back. The tray Exit item is the only real
  quit, and it goes through `MainWindow.Exit` — the `IsExiting` flag is what stops that
  shutdown being turned back into a hide. `Settings.CloseToTray` turned off is the other
  way out: the close still cancels, but it then goes through `MainWindow.Exit` too, so
  the icon comes down with the process rather than sitting in the tray until somebody
  mouses over it.
- `Common/DrivePlatform` — the one flag the shared drive modals bind to, so the
  "reconnect at sign-in" switch is hidden rather than shown-and-ignored on macOS.
- `Platforms/Windows/TapBorderHandler`, registered in `MauiProgram`, and the change notice in
  `Behaviors/Tap` — Windows only; see **Tappable borders**.
- `Behaviors/Hover` (hand cursor) and `Services/ModalHost` (Escape-to-dismiss) — Windows
  only, no-ops elsewhere.
- `AppShell` — on Windows it clears the visual-state transitions of the `SplitView` inside
  Shell's `NavigationView` once the platform view loads. The sign-in pages run with the
  flyout `Disabled` and the session switches it to `Locked`, which takes the pane from
  closed to open-inline. WinUI animates that, so the first page after signing in slid the
  sidebar in and reflowed the page under it. Without the transitions the pane snaps into
  place.

The `LoginPage`/`RegisterPage` Ctrl+Enter shortcut used to be in that list and no longer
is. The hook is started once in `MauiProgram` and both pages subscribe to the singleton,
because libuiohook allows one running hook per process. It is asked for as
`GlobalHookType.Keyboard`: Ctrl+Enter is all it is for, and the mouse half would put every
pointer move across the native boundary for nothing. macOS refuses a global hook until the
app is granted Accessibility access, so on a Mac where it has not been, `RunAsync` faults
at startup, that is logged with what to do about it, and everything else carries on —
subscribing to a hook that never started simply never raises. Linux is not a question
Helix can answer: libuiohook supports it, MAUI has no Linux head.

The Catalyst head ships with the **App Sandbox disabled** (`Platforms/MacCatalyst/Entitlements.plist`).
A sandboxed process cannot mount a network filesystem, write a LaunchAgent or touch the
real Desktop, so sandboxing it would break every platform service at once. That makes the
macOS build Developer ID / direct distribution, not Mac App Store.

## Tappable borders

Most of what can be clicked is a `Border` with a `TapGestureRecognizer`, because `Button` takes text
and not arbitrary content. MAUI 11 gives such a border a tab stop, a focus ring and Enter/Space on
Windows, but UI Automation still saw a plain pane: Narrator could not say what it was, whether it was
on, or press it. `Platforms/Windows/TapBorderHandler` replaces the border's platform view with
`TapPanel`, whose automation peer fills that in for every tappable border at once:

- it is a **button** that can be invoked; a **radio button** when `Tap.Selected` is set (tabs, themes,
  the copy to keep); a **check box** when `Tap.Checked` is set (row ticks, the password eye);
- its name is `SemanticProperties.Description`, or else the visible labels without icon glyphs, or else
  the tooltip. A tooltip that is not the name becomes the help text, so a status pill reads
  "Unreachable" followed by why.

A tap on anything other than a `Border` gets none of this, not even a tab stop. Wrap it in a `Border`
with the `TapArea` style and make the content `InputTransparent`. macOS needs no handler: MAUI marks a
view with a tap gesture as a button there, and `Tap` is a no-op, so the selected state is not spoken.

Banners are read out through `SemanticScreenReader` when they appear, since focus never moves to them.

## Borders and icons on whole pixels

**A border's stroke is one pixel, not two.** MAUI insets the outline of a `Border` twice on Windows:
`UpdatePath` asks the shape for bounds that already leave out the stroke, and then moves the path by
another half stroke. The line is centred a full stroke inside the edge instead of half of one, so a 1px
line straddles two pixels and is drawn across both at half strength. Every card, chip and input had a
soft double edge. `TapPanel` (the platform view of every `Border`, see above) rebuilds the outline half a
stroke in, each time MAUI sets it. It listens to the path's `RenderTransform` because that is the last
thing MAUI assigns, after a resize as well as after a change of shape. A border without a stroke is
left alone.

**Icon glyphs are centred by their line height.** WinUI gives Font Awesome a line 1.25 times the font
size and leaves the spare room under the glyph, so an icon centred beside text still sat 2 to 3px
above it. A larger `LineHeight` adds its room above the glyph instead, and at 1.45 the two are even.
`LineHeight="1"` looks like the neutral value and is the worst one: it cuts the line from the top. The
`Icon` style sets 1.45 on Windows only; macOS centres the glyph by itself, and there a line height
would push it down. Icons made in code take the `IconSm` style rather than repeating the font.

## Text built in code follows the language

The app starts in the language of the operating system and switches to the account's language only
after sign-in, when the drive rows already exist. `{l10n:Translate}` follows a switch by itself; text
built in a model does not. `HomeViewModel` therefore refreshes its rows' text and totals on every culture
change. It also refreshes the date in the header once a minute, because the window can stay open for days.

## A `Picker` bound to a value needs its items first

`UpdateDriveViewModel` loads `AvailableLetters` **before** it assigns `Drive`. A `Picker`
whose `SelectedItem` arrives while its `ItemsSource` is empty, or still holds the previous
drive's letters, selects nothing, and replacing the list afterwards does not select it
either — so the sheet opened with no letter chosen and every edit had to start by choosing
the same letter again.

## Sheets

`Services/ModalHost` shows one sheet at a time over a shared scrim. `ShowAsync` hides whatever
is open **in a loop** rather than once: another `ShowAsync` can open its sheet while this one
waits out the close animation, and taking over from it unhidden left that sheet on screen and
the open count one too high for good, which switched off every row shortcut. `HideAsync` only
touches the scrim when no sheet is current, because a late hide of a sheet that is no longer
the one showing would otherwise leave the open sheet with clicks passing through to the page
under it.

Escape and a tap on the scrim close a sheet without going through its viewmodel's own close
command, so a sheet that must not keep what was typed into it resets on the way **in** as well
— `UpdatePasswordModal.Reset` (and `CreateRecoveryKeyModal.Reset`) clears the viewmodel for
exactly that.

The add and edit drive sheets keep `IsBusy` — every field and button disabled — only while
they read the drive and the free letters, and those reads run on the thread pool. The current
network is read with `NetworkPinModel.BeginLoad`, which does not hold the sheet: it only feeds
the home-network row, and the read includes an ARP lookup of the gateway that is cached for ten
seconds, so it was paid again on most opens and kept Save greyed out for two to three seconds.
The pinned network itself is set before `BeginLoad` returns, so a save made before the read
finishes still carries it.

The drive groups and schedules sheets read and save through `Task.Run` for the same reason; none
of their handlers raises a picker. The Insights range buttons are never refused while the page
is loading: a tap applies the new range at once, and `LoadHistoryAsync` numbers its runs so only
the newest one writes the chart. Refusing the tap while `IsBusy` meant the first click on a range
during the initial load did nothing at all.

Each open of those two sheets takes a load number, and a load that is no longer the latest
writes nothing, clears no `IsBusy` and closes nothing. `ModalHost` closes a sheet on Escape or a
scrim tap without asking its viewmodel, so a load that was still reading kept running: "Duplicate"
on one drive, Escape, then "Add drive" filled the blank sheet with the first drive's host and
credentials, and a stale edit load cleared `IsBusy` over the next drive's empty form. Both
sheets also hide the passwords again on every open, like the adopt sheet — "show passwords" left
on for one drive otherwise showed the next drive's password in clear text.

The vault passphrase is a sheet too (`PassphraseModal` on `HomePage`), not
`DisplayPromptAsync`, because MAUI's prompt has no masked mode and showed the passphrase that
guards every NAS credential in clear text. `IPassphrasePrompt` is called from inside the
import and export handlers, so `PassphrasePromptService` cannot open a sheet itself: it sends
a `PassphraseRequestMessage` (an `AsyncRequestMessage<string?>`) and awaits whatever the Home
page replies. No reply — Home not on screen — is a cancel. A sheet's answer has to arrive
however it was closed, so `ModalHost` raises `Hidden` when the showing sheet goes away, and
Home turns that into a cancel for the passphrase sheet; without it, Escape or a scrim tap left
the handler awaiting an answer that never came. Home turns the same event into a
`SchedulesHiddenMessage` for the schedules sheet, which stops its next-run refresh timer and
its reloads after a schedule ran; otherwise a sheet closed with Escape kept both going, unseen,
for the rest of the session.

`SettingsPage` hides its open sheet in `OnDisappearing`, as `HomePage` does. A sheet left open
when the sidebar moved to another page kept `ModalHost`'s static open count up, and every row
shortcut on Home stayed refused. The adopt sheet numbers its loads like the add and edit sheets. Too short and mismatched passphrases are
refused inline on the sheet, before the handler sees them.

**A sheet's result belongs to the opening that asked for it.** Escape and a tap outside close a sheet without telling its
viewmodel, so a slow save can finish after another drive's sheet is open. Commands note `_load` (or the form object) before
awaiting and close, clear or fill the sheet only if it is unchanged; the messages about what was saved are always sent. The
menu shortcuts that open a sheet do nothing while one is open, since reopening the add sheet empties its form.

## XAML conventions

XML namespace prefixes are consistent across every page and modal:

- `vm:` — the file's viewmodel namespace (`x:DataType`)
- `views:` — sibling views in the same feature
- `l10n:` — `Helix.App.Localization`, for `{l10n:Translate Key}` and `LocalizationResourceManager`
- `controls:`, `behaviors:`, `converters:`, `icons:`, `models:` — the matching folders
- `local:` — the root `Helix.App` namespace (only `AppShell.xaml` needs it)
