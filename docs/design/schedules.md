# Schedules

Design rationale moved out of CLAUDE.md. Read before changing this area; update it when the reasoning changes.

## Schedules

A `Schedule` connects or disconnects a group, or every drive, or runs a sync job, at a time of day
on chosen weekdays — "connect *Office* at 07:00 on weekdays", "disconnect everything at 23:00",
"run *Photos* at 02:00". The
command line and Task Scheduler could always do this; next to nobody sets that up, and it
cannot run behind the idle lock. The sheet is under **Drives → Schedules** (Ctrl+T).

`RunDueSchedules` is the whole of the rule, and `ScheduleService` asks it every twenty
seconds for the length of a session. It starts beside `StorageAlertService` and stops where
that does — sign-out, not the idle lock — because a schedule is the user's standing
instruction, like the watchdog's reconnects, and not a keyboard the lock should stop.

The time is **wall-clock local time**, compared through `ILocalTimeZone`, which clears
`TimeZoneInfo`'s cache on every read: a laptop that changes time zone means 07:00 where it
now is. `Schedule.DueOccurrence` finds the latest occurrence at or before now and calls it
due when it is later than both the last run and the last edit, and **no more than ten
minutes old** (`RunDueSchedules.Grace`). The grace is the design, not a tolerance:

- An occurrence missed by more than that is **skipped, not run late.** A laptop opened at
  08:00 after sleeping through 23:00 must not pull every drive down the moment it wakes,
  and a "connect at 07:00" opened at 10:00 is what auto-connect is for anyway. Ten minutes
  still covers a resume a little after the hour and a sign-in at the time itself.
- A schedule saved **after** its time today waits for the next occurrence. Without the
  edit stamp as a floor, creating "23:00" at 23:05 fired it on the spot.

`LastRunOnUtc` is stamped and saved **before** the drives are touched, so a run that fails,
hangs or crashes the app is not retried every twenty seconds for the rest of its grace. A
failed run is reported, not repeated; the watchdog and the user own it from there.

Schedules due in the same pass run in order of occurrence, then of creation, then of id.
`List.Sort` is not stable and the repository returns rows in no fixed order, so "disconnect
all at 07:00" and "connect Office at 07:00" used to leave Office mounted or not at random; the
one made later now always runs last.

The changes of offset are handled in `Schedule.ToUtc`. A time the **spring-forward skips** runs
at the end of the gap, found by stepping a minute at a time: offset changes are minute-aligned,
so a minute step lands on the end exactly, where a larger step overshot it and a schedule saved
just after the gap could come out later than its edit stamp and fire. In the hour a **fall-back
repeats**, `ConvertTimeToUtc` picks the later instant; the earlier one is taken instead, since
that is when the wall clock first showed the time, and taking the later let a schedule saved
after its time in that hour fire at once. `LatestOccurrence` compares instants, not wall-clock times:
at 02:02 in the second pass the clock reads earlier than 02:55, and comparing the readings skipped a
02:55 run that was only seven minutes old.

`Common/ScheduleText` names the weekdays from `AppResources.Culture`, not the thread's culture:
that is where `CultureSwitcher` puts the language Helix is set to.

The run itself is `DriveMountBatch`, the same work as a group or a selection — suppression,
parallel mounts, stamps, one aggregated failure. Like a group button it **ignores
`AutoConnect`**: the user named these drives when they wrote the schedule. It **does** honour
the home-network pin on a connect, as the startup connect does: a pinned drive with no away
address is left out when the laptop is elsewhere, because a 07:00 "connect Office" at home on
a Saturday would otherwise probe, and try to wake, a NAS across town. A disconnect ignores
the pin — a drive mounted through its away address should still come down at 23:00.

A schedule names a group by id, with a **cascading foreign key**: deleting a group deletes
the schedules that name it. That is the one place `DriveGroup` is referenced from another
table rather than the other way round; a schedule whose target has gone could only fail at
its next run. `ScheduleRepositoryTests` holds SQLite to that, since EF's in-memory cascade
would hide a missing `PRAGMA foreign_keys`.

Deleting a drive removes it from its groups, which can leave a group with **no drives** —
a state `CreateDriveGroup`/`UpdateDriveGroup` refuse but nothing else prevents. Such a group
fails, both from its button (`ConnectDriveGroup`) and from a schedule (`RunDueSchedules`),
with `DriveGroupErrors.NoMembers`. It used to succeed with nothing to do, so a 07:00
"connect Office" announced "Connected Office" with nothing mounted. That differs from a
pinned group whose members are all filtered out as away, which still succeeds quietly:
there the drives exist and were deliberately skipped.

Each row in the sheet says **when the schedule next runs** and **when it last ran**. Without
that, a schedule could only be trusted by waiting for it: a wrong weekday, an AM/PM slip in the
time picker or a switch left off showed up the next morning as drives that did not come up.
`Schedule.NextOccurrence` is the forward twin of `LatestOccurrence` and applies the same
clock-change rules through `ToUtc`, so the sheet cannot promise a time the runner would not use:
a time the spring-forward skips shows the end of the gap, and during the second pass of a
fall-back hour a time already taken in the first pass shows next week. It is pure calendar and
ignores `IsEnabled` — the row says **Paused** instead, so flipping the switch updates the line
without a reload. It ignores the ten-minute grace too: a run missed because the computer slept
is not the next run. The day reads as today, tomorrow, a weekday name inside the week, and a
date a full week out, where a weekday name alone would read as today. "Last ran" is
`LastRunOnUtc`, which is the occurrence, not the moment the drives finished.

The sheet keeps those lines current while it is open: a dispatcher timer re-reads the next run
every thirty seconds (only while the sheet is shown), and `ScheduleService` sends
`SchedulesRanMessage` after a scheduled run so the sheet reloads and "last ran" moves. Without
that, a sheet left open past 07:00 still promised "today at 07:00".

A reload replaces every row, so it also re-points `Editing` at the new row with the same id. The
editor saves `Editing.IsEnabled`; left on the old row, a schedule paused from its switch after the
reload would be silently re-enabled by saving the edit.

**Run now** runs one schedule immediately through `RunSchedule`, which shares `ScheduleRunner`
with `RunDueSchedules`: the same group lookup, empty-group failure, home-network pin and
`DriveMountBatch`, so a test run behaves like the real one. It exists so a schedule can be
checked when it is written instead of the next morning. It does **not** stamp `LastRunOnUtc`:
that stamp means "this occurrence has been handled", and a manual run at 06:55 must not stop the
07:00 run or claim it happened. A disconnect asks through `DisconnectConfirmation`, as a group's
disconnect button does. The result goes to the banner, not the tray: the user is looking at the
sheet. The post-run poll runs on a background thread, as the timed path's does.

The editor warns when the schedule being written **clashes** with another: enabled, the opposite
action, the same minute, at least one shared day, and targets that overlap ("every drive" overlaps
everything; two groups overlap when they share a drive). `Core/Schedules/ScheduleClashes` is the
rule. It is a warning, not a refusal: "disconnect everything at 23:00, then connect Backups at
23:00" is a legitimate way to leave only Backups up, and the run order above makes it
deterministic. The warning says which one wins rather than calling it wrong. Toggling a row's
switch updates the loaded snapshot so the warning follows it without a reload.

## Schedules that run a sync job

`ScheduleAction.RunSyncJob` targets a sync job through `Schedule.SyncJobId`, a nullable foreign key
that **cascades** like the group one: deleting a job deletes the schedules that run it. The entity
keeps exactly one kind of target — a sync-job schedule drops any group id and a drive schedule drops
any job id (`Schedule.Target`) — so nothing downstream has to decide which one wins.

`ScheduleRunner` does not run the job. It resolves the name and returns a `ScheduleRun` whose
`StartsSyncJob` is set, and `ScheduleService` starts `RunSyncJob` on its own `Task.Run` with its own
scope. A job can take hours; run inside `RunDueSchedules` it would hold that pass's scope, the twenty-
second loop and every drive schedule due behind it. `LastRunOnUtc` is still stamped before anything
starts, so a job that runs past its grace is not started again. A job that is still running when the
next one is due is refused by `SyncJobGate` and reported as failed rather than queued.

The job runs **unattended**: a mirror copies and leaves its deletions (see `files.md`, Mirror safety).
**Run now** does the same, so a test run behaves like the scheduled one and the sheet never deletes
without the Files page's question. The report is the Files page's summary line, plus the count of
deletions left; it is a warning rather than a success when anything was left, failed or held.

Clash detection ignores sync-job schedules in both directions: connect/disconnect clashes are about
two schedules fighting over a drive, and a job does not mount anything. The vault does not carry
them, because it does not carry sync jobs (local paths rarely mean the same thing on another machine);
`ExportDrives` leaves them out, and `CreateSchedule.Validate` refuses a `RunSyncJob` without a job id,
which is how an import from a hand-edited vault drops one.

The sheet's target picker swaps between drive targets and sync jobs when the action crosses that line,
setting `Targets` before `SelectedTarget` (a `Picker` needs its `ItemsSource` first).

Each run says what it did, through the tray balloon when the icon is up and the banner
otherwise — the `HotkeyService` rule. A scheduled disconnect that just happens, with nothing
said, reads as the NAS falling over. Schedules and groups travel in the vault with the drives
(see **What the vault carries**).

