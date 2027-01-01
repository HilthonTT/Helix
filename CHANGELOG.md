# Changelog

All notable changes to Helix are recorded here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

Releases before 2.5.0 are described on the
[GitHub releases page](https://github.com/HilthonTT/Helix/releases).

## [Unreleased]

## [2.8.0] - 2027-01-01

A security release. If your NAS is monitored over plain HTTP, monitoring pauses until you turn on HTTPS or accept the
unencrypted connection.

### Security

- **Updates can no longer take you back to an older version.** Helix refuses a download that holds an
  older build than the one installed, even if it is correctly signed.
- The sign-in page now slows down repeated wrong passwords, like the lock screen. Signing out of the lock
  screen used to get around the delay.
- A copied recovery key is not synced to your other devices, and on Windows stays out of the clipboard history.
- macOS: opening a folder on a share can no longer start an app disguised as a folder.
- The NAS monitor limits how much a server can send and ignores malformed replies that could use up memory
  or stop the health check.
- **The NAS monitor no longer signs in without encryption unless you accept it.** If your NAS only offers plain
  HTTP, the NAS page asks you once. It switches to HTTPS by itself when the NAS offers it.
- QNAP: a refused password is no longer repeated in a web address, where the NAS could log it.
- Release downloads can be verified with `gh attestation verify`.

## [2.7.0] - 2026-12-27

A new look, a terminal interface, and fixes for the idle lock and schedules.

### Added

- **Helix in the terminal.** `helix-tui` shows and controls your drives from the keyboard. Windows only,
  and built from source for now.

### Changed

- **A new look.** Helix has a new logo, a calmer blue and slate color scheme, and the same shapes, fonts and
  spacing on every page. Dark is the new default theme; if you picked a theme, you keep it, and Crimson is still there.
- **The logo and sign-in artwork follow your theme.** Midnight, Amethyst, Sand, Glacier and Crimson each have
  their own.
- **Drives has its own place in the sidebar**, below Dashboard, instead of a tab.

### Fixed

- **Windows: Helix could lock itself while you were using it** after the computer had been asleep.
- A schedule could be skipped in the hour that repeats when the clocks go back.
- The drive list and weekday names kept the old language after you changed it.
- Double-clicking a group could start it twice, and a drive could be acted on twice while a question was open.
- After switching accounts, the dashboard could show the previous account's NAS health for two minutes.
- The tray menu could briefly go back to an older state.
- The recovery key window could be closed before the key was shown.
- Log file dates were wrong with some regional calendars.

## [2.6.1] - 2026-12-24

Clearer storage and drop charts, and fixes for sync jobs, NAS checks and the Mac app.

### Added

- **See when drives drop.** Insights shows lost connections by weekday and hour over the past twelve
  weeks, and names the worst hour when one stands out.
- **See how full each drive is.** Connected drives, and each volume on the dashboard, have a bar that
  turns yellow from 80% and red from 90%.

### Changed

- **Storage over time is easier to read.** The chart has dates and percentages, shows days without
  readings as a dotted line, and continues with a dashed forecast when a volume is filling up.
- Drops by drive are drawn as bars, and charts redraw only when their numbers change.
- Borders are sharper on Windows, and icons line up with their text.
- **Diagnosis tells a blocked check from a silent server.** When a firewall or the name server gets in
  the way, Helix says so and still tests the share.

### Fixed

- **macOS: a sync job could copy to the Mac itself.** With the NAS drive disconnected, the job filled
  the empty folder left behind and reported success. It now stops and says the folder isn't available.
- **macOS:** importing a vault failed before the file picker opened, Helix could freeze while the menu
  bar icon was updating, and an open menu could run a different item than the one you chose.
- **NAS health alerts could stop for every NAS** when one server refused Helix's first request or sent a
  page in an encoding Helix didn't know.
- **A slow save could close or change the next window you opened**, losing what you had typed there. The
  same went for looking up a MAC address, browsing shares and changing a server password.
- Ctrl+A no longer empties an Add drive window you are filling in.
- **Recovery times were too short.** A drive that came back at the first attempt was recorded as
  recovering in no time. Drops recorded before this version keep their old times.
- Changing whether a drive is persistent was reported as not saved when only reconnecting it failed.
- Away from home, testing a connection or changing a server password could try the password on another
  computer that has your NAS's home address.
- Signing in as someone else while drives were still connecting could show the previous user's drives.
- The startup and desktop shortcuts work when your Windows user name has letters such as Ł or 日.
- Removing duplicates failed if you chose another folder during the scan.
- Helix starts in your Windows display language, not the language of your regional format.
- The tray menu on Windows shows `&` in drive and group names.

## [2.6.0] - 2026-12-21

Safer mirror backups, a check on who your NAS really is, and daily copies of the Helix database.

### Added

- **Daily database backups.** Helix keeps a copy of its database for each of the last seven days it
  was started, in the `Backups` folder beside it, and only copies a database that passes a check.
- **A reminder to export your drives.** If you haven't exported a vault for 90 days, Helix says so
  when you sign in, at most once a month. The daily copies can't be opened on another computer; a
  vault can.
- **Helix notices when a NAS's certificate changes.** It remembers the certificate a NAS shows over
  HTTPS and refuses a different one before sending any password. If you renewed the certificate
  yourself, choose **Trust new certificate** on the NAS page.

### Changed

- **A mirror tells you what it will delete before you agree.** The question now gives the number of
  files and the first few names, and the run deletes only those files.

### Fixed

- **A mirror could delete the only backup of a file you had moved.** When copying the file to its
  new place failed, because it was open in another program or the disk was full, the mirror still
  deleted the old copy. If any file can't be copied, nothing is deleted now, and Helix says so.
- **Some questions could be answered from behind the lock screen.** A dialog left open when Helix
  locked itself could still restart or shut down a NAS, run a mirror, remove duplicates, or delete
  a schedule, sync job or drive group. An answer given while Helix is locked is now ignored.

## [2.5.6] - 2026-12-18

A clearer dashboard, keyboard and screen reader support on Windows, and better translations.

### Changed

- **Clearer dashboard overview.** Drives and storage each have one card instead of being
  spread over three, and the activity chart and NAS health moved up beside them.
- A count of zero is no longer shown in red or yellow, so color on the dashboard means
  something needs attention.
- Tabs use a quiet outline instead of solid red, so the main button on a page stands out.
- The selected page in the sidebar is highlighted across its full width.
- The drive search box is wider, and drop-down lists no longer show a box inside a box.
- **Red now means a fault.** A drive you disconnected yourself, or never connected, is grey. A
  connection that was lost shows a red **Dropped**, and the overview counts the drives that
  need attention separately.
- The dashboard overview moves to two columns or one in a narrow window.
- The audit log search box is wider.
- **Better translations.** German, French, Dutch, Indonesian and Japanese were reviewed from
  end to end, and about 450 texts that were wrong, inconsistent or machine-translated were
  corrected.

### Fixed

- **Screen readers can use Helix on Windows.** Tabs, icon buttons, status pills and tick boxes were
  announced as nameless panes that could not be pressed. They now say what they are and
  whether they are on, and notifications are read out.
- In the drive list, Up and Down move from drive to drive again and stop at the ends, and Tab no
  longer stops at every button in a row. Sorting a list and choosing which duplicate to keep now
  work from the keyboard too.
- The sidebar showed "0 TB" of storage while no drive was connected; it now shows "–".
- "Signed in" wrapped in the middle of the word in the sidebar in some languages.

## [2.5.5] - 2026-12-16

Fixes for changing a server password, mirror backups and sync jobs.

### Fixed

- **Change server password could save a mistyped password as checked.** While a drive on
  that server was connected and only the password changed, Windows answered from the
  existing connection without ever trying the new password, so a typo was reported as
  checked and saved on every drive on that server. Helix now says the password wasn't
  checked whenever a drive on that server is connected.
- **Save without checking appeared after the NAS turned the password down.** It now only
  appears when the server can't be reached; a wrong password is never saved.
- **A mirror could delete backed-up files after a folder was moved.** A folder replaced by
  a shortcut (a junction or symbolic link), or a OneDrive file made online-only, was
  quietly left out of the source, and the mirror then deleted its copy from the backup.
  These now count as unreadable, so the mirror keeps its deletions for later and says so.
- Deleting a sync job while a schedule is running it is refused with a message. It used to
  make the run report a failure after its files were copied.
- A sync job whose destination folder can't be created now says the folder is unavailable
  instead of showing an unexpected error.
- The dashboard storage card showed the same storage in two different units, both labelled
  TB (for example 4.0 TB and 3.6 TB for one 4 TB volume). The whole card now uses the units
  Windows Explorer uses.
- On macOS, a file name containing a backslash no longer shows as an extra folder in the
  folder size map.

## [2.5.4] - 2026-12-14

Backups on a timetable, one place to change a NAS password, and a map of what fills a folder.

### Added

- **Schedules can run sync jobs.** A schedule now has a third action, **Run a sync job**:
  "run *Photos backup* at 02:00 every day". The job runs in the background, so drive
  schedules due at the same time don't wait for it, and the result arrives as a tray
  notification or a banner. **Run now** in the schedule sheet tries it straight away.
  - A **mirror** job run by a schedule copies but **never deletes**. Helix asks before a
    mirror deletes anything, and nobody is there to answer at 02:00, so files the mirror
    would remove stay in the destination and the notification says how many. Run the job
    from **Files** to delete them.
  - Deleting a sync job deletes the schedules that run it. These schedules are not included
    in a vault export, just as sync jobs aren't.
- **Change server password.** Changed your password on the NAS? Right-click any drive on
  that server and choose **Change server password…**. Every drive on that server that signs
  in with the same account gets the new password; drives using another account, such as a
  guest share, are left alone. The sheet lists the letters it will change.
  - Helix checks the new password with the server before saving, so a typo is caught on
    the spot. While drives on that server are connected, Windows can't check it; Helix then
    saves it and says it wasn't checked. If the server can't be reached at all, **Save
    without checking** stores it anyway.
  - If the NAS monitor has its own sign-in for that server with the same old account, it
    is updated too.
- **Folder size map.** **Files → Folder sizes** now draws the folder's contents as a map
  of blocks sized by how much space each subfolder takes, above the list. Hover over a
  block for its name and size; click it to open that folder.

### Changed

- The same sync job can no longer run twice at once. Starting a job that is already
  running, from the Files page or a schedule, is refused with a message.
- Updated CommunityToolkit.Maui to 18.0.0.

### Upgrading

- The database gains a column linking schedules to sync jobs. The upgrade runs by itself
  on first start; there is nothing to do. Existing schedules, drives and sync jobs are
  unchanged.

## [2.5.3] - 2026-12-11

A new look for Helix, and fixes for the NAS monitor, updates, connecting and the dashboard
charts.

### Changed

- **A new logo and sign-in screen.** The pixel helix is replaced by a line-art double helix:
  in the app, the tray and the taskbar, on the sign-in, register and lock screens, in the
  README and on the documentation site. The sign-in screen shows a tall helix over a fine
  crimson grid, fading out at both ends.
- Every screenshot and animation on the documentation site and in the README is re-recorded
  from this version.

### Fixed

- **QNAP and UGREEN accounts are no longer locked out by the NAS monitor.** When a NAS
  refused one optional reading (such as the firmware check), Helix set aside the account
  that had just worked and signed in with the next drive's account, which on QNAP counts
  towards its IP lockout. Only the main status reading does that now, as on Synology.
- **An update download that stalls no longer hangs.** If the connection went quiet mid-way,
  Settings stayed on "Downloading NN %" until Helix was restarted. It now gives up after
  60 seconds of silence and says the download failed, so you can try again.
- **No more "timed out" banner over a drive that connected.** Connecting a drive from its
  row, the tray or the command line could report a timeout when the mount had completed a
  moment later.
- **No duplicate reconnects after signing out and back in.** A reconnect still running from
  the previous session could make the watchdog start a second one for the same drive.
- **Dashboard and audit log charts:**
  - Charts removed from the page (such as the NAS gauges, rebuilt every two minutes) no
    longer stay in memory.
  - Hovering the donut charts only shows a tooltip over the ring itself.
  - Very small bars no longer draw upside down.
  - Deleting a drive while the overview was loading no longer leaves it in "Drops by drive".
  - The audit log's percentages add up to 100% again; old entries from before 2.3 were
    counted but not shown.
- The tray icon could fail to come back when Windows Explorer restarted twice in quick
  succession.
- Cancelling an update check is no longer reported as "GitHub could not be reached".

### Upgrading

- Nothing to do: settings, drives and the database are unchanged.

## [2.5.2] - 2026-12-08

A dashboard that shows the whole estate at a glance, charts in the audit log, and
Synology support in the NAS monitor.

### Added

- **A new dashboard overview.** The dashboard opens on an **Overview** tab:
  - drive and NAS status at a glance, and the six latest events;
  - reliability (drops, recoveries, failed reconnects over 30 days) and storage (used,
    free, capacity) figures;
  - donut charts for connectivity, storage by volume and drops by drive;
  - a stacked bar chart of connection activity over the past 14 days;
  - one card per NAS with CPU and memory gauges, network throughput and storage use.

  The drive list moved to the **Drives** tab, at full width. Helix remembers which tab you
  left open, and Ctrl+F switches to **Drives** before focusing the search.
- **Connect all in the dashboard header**, one click from where Helix opens.
- **Charts in the audit log.** The page opens with four totals (all events, average per day,
  drops, drives involved), a pie chart of events by type and a daily trend, all over the
  past 30 days. A search narrows the list, not the charts.
- **Synology in the NAS monitor.** DSM 7 (and 6.2) systems behind your drives are found
  and shown like QNAP and UGREEN: CPU, memory, network, temperature, volumes with their
  RAID type, disks, UPS, firmware updates, restart and shut down.
- **CPU and memory gauges** on the NAS monitor page.

### Changed

- The section buttons on the Files page (and the Insights ranges) switch instantly; they used
  to stay grey under the pointer for a moment before turning red.
- Updated SkiaSharp, xUnit and the documentation website's packages.
- Every screenshot and animation on the documentation site and in the README is re-recorded
  from this version.

### Upgrading

- Nothing to do: settings, drives and the database are unchanged.
- The dashboard now opens on **Overview**. Click **Drives** once and Helix keeps opening there.

## [2.5.1] - 2026-12-07

Signed updates, macOS builds again, and a new look for Helix.

### Added

- **macOS builds are back.** 2.4.0 to 2.5.0 shipped for Windows only, because the .NET 11
  Mac toolchain needs Xcode 27.2 and GitHub's build machines did not have it. This release
  attaches `Helix-v2.5.1-macos.zip` again, and a Mac still on 2.3.6 can update from the app.
  The bundle is unsigned, so right-click → **Open** the first time.

### Security

- **Signed updates.** Releases now carry a signature manifest, and Helix refuses an
  update whose archive is not signed with the Helix release key, on top of the existing
  SHA-256 check. Earlier versions keep updating as before; the check applies to updates
  made *from* this version onwards.

### Changed

- **New logo.** The smooth gradient helix is replaced by a pixel double helix in the
  same crimson. It is the app icon, the splash screen, the window and taskbar icon and
  the tray icon, drawn pixel-sharp at every size down to 16 px.
- **Sign-in, register and lock pages.** The artwork beside the form is now a large
  pixel helix on a dark dot field, with *Helix* and the version at its lower left.
- **A crisper look throughout.** Cards, sheets, fields, buttons, chips and status pills
  have square corners instead of rounded ones, dialogs cast a lighter shadow, and table
  headers and sidebar sections are set in small uppercase monospace. The sidebar's
  *Helix* carries the same crimson square as the logo.
- **Documentation site and README** follow the same style, with every screenshot and
  animation re-recorded from this version.

### Upgrading

- Nothing to do: settings, drives and the database are unchanged.
- Updates from 2.5.1 onwards must be signed. Releases published on GitHub are; an
  archive from anywhere else is refused by the updater.

## [2.5.0] - 2026-12-06

Helix now watches the NAS itself, not only the drives mounted from it.

### Added

- **NAS monitor.** A new **NAS** page in the sidebar, between the drive pages and the
  audit log, shows how the box behind your drives is doing:
  - live CPU, memory, network and temperature tiles, with CPU and memory charted over
    the last five minutes (kept in memory, never stored),
  - health issues, or *Everything looks healthy*,
  - storage pools with RAID level, state (*Healthy*, *Degraded*, *Rebuilding* …) and
    how full each one is,
  - every disk with model, size, temperature, health, power-on hours and whether it is
    asleep,
  - fans, the UPS charge, and a note when new firmware is available.

  The page refreshes every five seconds, and only while it is open.
- **Supported systems**: QNAP (QTS and QuTS hero) and UGREEN (UGOS Pro), read through
  their own web interfaces.
- **Automatic detection.** You don't add a NAS by hand. Helix checks every server your
  drives connect to and lists each QNAP or UGREEN it finds. It signs in with the
  accounts your drives already use, most recently connected first. A NAS leaves the
  page when you remove the last drive on it. **Search again** retries on demand.
- **Away from home**, the NAS is reached the same way as the drives: through a drive's
  away address, such as a Tailscale or VPN address.
- **Use another account.** When no drive account may read the status (it usually takes
  an administrator), the page offers a dedicated sign-in for that NAS, with the
  detected port and HTTPS setting editable. Its password is kept in the encrypted
  database alongside the drive passwords.
- **Restart and shut down** the NAS from the page. Helix asks first and reports the
  result in a banner. Drives on that NAS drop while it is down, and the watchdog
  reconnects them when it comes back.
- **NAS health alerts.** While Helix runs it checks every NAS every two minutes, and
  again whenever a drive is added, changed or removed. Each new problem is announced
  once, in the tray or as a banner (an error banner when critical):

  | Problem | When |
  | --- | --- |
  | Pool degraded, corrupted, rebuilding or warning | as the NAS reports it |
  | Pool nearly full | 90 % used (critical at 97 %) |
  | Disk failing or warning | as the NAS reports it |
  | Disk running hot | 55 °C (critical at 62 °C) |
  | CPU running hot | 85 °C (critical at 95 °C) |
  | System running hot | 60 °C |
  | Fan fault | when the NAS marks a fan as faulty |

  A problem that gets worse (a pool going from 92 % to 98 %) is announced again as
  critical. A reading hovering at a limit does not alert over and over, and a NAS that
  was unreachable for a while does not replay old problems when it returns.
- **Dashboard card.** A **NAS health** card under the connectivity chart shows each NAS
  with its CPU, memory, hottest disk and first problem.
- All new screens and messages are translated into English, German, French,
  Indonesian, Japanese and Dutch.
- A [NAS monitor](https://hilthontt.github.io/Helix/docs/nas-monitor) page on the
  documentation website, with troubleshooting.

### Security

- An account the NAS refuses (wrong password, two-step verification, or not allowed to
  read the status) is not tried again for 30 minutes, so Helix never trips QNAP's IP
  access protection and locks your computer out of its own shares.
- Accounts with two-step verification are reported, never attempted.
- Helix never reads SMART data directly: those requests keep disks awake. It relies on
  the health the NAS already derives from SMART.
- NAS addresses and passwords are kept out of the log files.

### Upgrading

- The database gains a table for detected NAS systems. The upgrade runs by itself on
  first start; there is nothing to do.
- Nothing changes for drives, groups, schedules or sync jobs. If you don't own a QNAP
  or UGREEN NAS, the NAS page simply stays empty.

### Known limitations

- QNAP's API does not report RAID state for every volume. When it doesn't, the pool
  shows no state and only the space rule applies.
- A NAS web interface moved off its usual ports (443, 8081, 8080 and 80 for QNAP; 9443
  and 9999 for UGREEN) is not found.
- macOS builds are not attached to this release.

[Unreleased]: https://github.com/HilthonTT/Helix/compare/v2.8.0...HEAD
[2.8.0]: https://github.com/HilthonTT/Helix/compare/v2.7.0...v2.8.0
[2.7.0]: https://github.com/HilthonTT/Helix/compare/v2.6.1...v2.7.0
[2.6.1]: https://github.com/HilthonTT/Helix/compare/v2.6.0...v2.6.1
[2.6.0]: https://github.com/HilthonTT/Helix/compare/v2.5.6...v2.6.0
[2.5.6]: https://github.com/HilthonTT/Helix/compare/v2.5.5...v2.5.6
[2.5.5]: https://github.com/HilthonTT/Helix/compare/v2.5.4...v2.5.5
[2.5.4]: https://github.com/HilthonTT/Helix/compare/v2.5.3...v2.5.4
[2.5.3]: https://github.com/HilthonTT/Helix/compare/v2.5.2...v2.5.3
[2.5.2]: https://github.com/HilthonTT/Helix/compare/v2.5.1...v2.5.2
[2.5.1]: https://github.com/HilthonTT/Helix/compare/v2.5.0...v2.5.1
[2.5.0]: https://github.com/HilthonTT/Helix/compare/v2.4.5...v2.5.0
