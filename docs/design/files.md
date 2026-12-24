# Files: sync jobs, folder sizes, compare, duplicates

Design rationale for the **Files** page. Read before changing this area; update it when the reasoning changes.

## Why these four, and why not mounting remotes

The page borrows the file-level half of rclone — `copy`/`sync`, `ncdu`, `check`, `dedupe` — and
deliberately not its other half, mounting cloud remotes. A remote mount needs WinFsp or macFUSE,
which is exactly what `drives.md` rules out for SFTP. Everything here works on any path the OS can
already open, so it works on Helix's drives (through `INasConnector.GetMountPath`) and on local
folders alike, with no third-party driver.

## Layering

`IFileStore` (`Application/Abstractions/Files`) is the only thing that touches the file system:
listing, hashing, copying, deleting. Everything that decides — what differs, what to copy, what to
delete, which files are duplicates — is in the Application layer and runs against a fake store in
`Application.UnitTests`. The one implementation, `Infrastructure/Files/FileStore`, is plain
`System.IO`, so it is not one of the per-OS platform seams and is registered outside
`AddPlatformServices`.

Long operations take an `IProgress<FileProgress>` and a `CancellationToken` as extra `Handle`
parameters. The viewmodels run them through `FileToolViewModel.RunToolAsync`, which starts them with
`Task.Run`, throttles progress to one UI update per 150 ms (`ThrottledProgress`, which marshals itself
to the main thread) and owns the cancellation source. Cancellation is reported as
`FileErrors.Cancelled`, except for a sync run, which records what it did before it stopped.

## Paths

`FolderPaths.Normalize` accepts only fully qualified paths, turns `Z:` into `Z:\`, and trims the
trailing separator from anything but a root, so a job saved as `Z:\Photos\` and one saved as
`Z:\Photos` are the same job. Comparison of paths is `IFileStore.PathComparison`:
case-insensitive on Windows and macOS. A Linux NAS can hold `a.txt` and `A.txt` side by side; on
those hosts the first one listed wins and the other is reported as neither missing nor different,
which is the same answer Explorer and Finder give.

`FilePairs.Validate` refuses a source and destination that are the same folder or nested in each
other. Mirroring a folder into its own subfolder would copy the backup into the backup on every run.

## Comparing files

The default is **size and modified time**, with a two-second tolerance: FAT and some NAS
filesystems store times at two-second resolution, and a copy that lands a second off must not be
copied again on every run. **Checksum** (SHA-256) compares only pairs whose sizes already match. A
different size is always a difference. It is opt-in because it reads every byte of both sides over
the network.

`FileStore.CopyAsync` writes to `<name>.helix-partial` and renames over the target, so an interrupted
copy never leaves a half-written file under the real name. It then sets the source's modified time on
the copy, so the next run sees the two as equal. Listing skips `.helix-partial` files and System-attributed
entries (`System Volume Information` and `$RECYCLE.BIN` would otherwise count as unreadable on every
drive root). It does not follow reparse points (junctions, symlinks, OneDrive online-only files),
which also avoids junction loops, but it **counts each one as unreadable** rather than dropping it
silently. A folder moved elsewhere and replaced by a junction, or a file made online-only, used to
vanish from the source listing; with nothing unreadable the mirror then deleted its backup. Counted,
it holds the deletions like any unreadable folder.

A file that cannot be hashed in Checksum mode (locked by another program, removed mid-run, an SMB
hiccup) is counted as unreadable on its side and is neither copied nor counted identical; it used
to fail the whole run as `FolderUnavailable`, so one open mailbox stopped every backup. A source
file that could not be hashed counts towards holding deletions, exactly like an unreadable folder.

## Mirror safety

Mirror is the only operation that deletes something the user did not point at, so it has four guards:

- **Unreadable source, no deletions.** If any part of the source could not be listed, a file missing
  from the listing may only be unreadable, not gone. Copies still happen; deletions are held and
  the run says so (`SyncDeletionsHeld`). rclone does the same after an I/O error.
- **Failed copy, no deletions.** Copies run first, and if any of them fails every deletion is held and
  the run says so (`SyncDeletionsHeldByFailures`). A file moved in the source is one copy and one
  deletion; when the copy failed (locked, disk full) and the deletion went ahead anyway, the backup
  lost its only copy of that file.
- **Empty source, no run.** A source that lists no files while the destination has some is refused
  outright (`FileErrors.MirrorOfEmptySource`). That is the signature of a share that mounted empty
  or a USB disk that was not plugged in, not of a user who wants their backup wiped.
- **Asked every time, about these files.** Running a mirror job first plans its deletions
  (`Request.DeletionsOnly`, a dry run that compares by size and time even for a Checksum job, since
  hashing cannot change what is missing and would read everything twice), then asks in a dialog that
  gives the count and the first few names. The run gets that list back as `ApprovedDeletions` and
  deletes nothing outside it: a file that turned up in the destination, or vanished from the source,
  between the question and the run is left and reported (`SyncDeletionsUnconfirmed`).
  Copy jobs do not ask, because they never delete.

The destination folder, or at least its parent, must exist before anything is created. Checking only
the root was not enough: on macOS the root of every mount point is `/`, so a job pointing at a
disconnected share would have quietly built its folder tree on the local disk. One missing level is
allowed, so a job can create its own `Backups\Photos` inside an existing `Backups`. Folders emptied by a mirror are removed only if the source does not have them, so an empty
folder that exists in the source survives.

**Unattended runs leave deletions alone.** A schedule runs a job with `RunSyncJob.Request.Unattended`.
Nobody is there to answer the mirror question, and the rule is that a mirror deletes only after being
asked, so an unattended mirror plans its deletions, performs none of them, and reports the count as
`SyncJobRun.DeletionsLeft`. It is a copy with a reminder. Letting a schedule delete because the user
"agreed when they wrote it" would mean a share that mounted with half its folders missing at 02:00
— not unreadable, just absent, which the unreadable-source guard cannot see — empties the backup
with no one watching. Running the job from the Files page applies the deletions after the usual
question.

**One run per job at a time.** `Core/Files/SyncJobGate` refuses a second non-preview run of a job that
is already running (`SyncJobErrors.AlreadyRunning`). A schedule can now start a job while the user
runs it by hand, and two runs writing the same `.helix-partial` names would trip over each other. The
gate is in-process and keyed by job id; a preview is not gated, since it writes nothing.

**Preview** (`RunSyncJob.Request.DryRun`) runs the comparison and returns the plan without touching
anything or stamping the job's last run.

**A disconnected drive's folder is not the drive.** macOS keeps the empty mount folder after an unmount, so
the folder check alone let a scheduled job copy a whole source onto the Mac's own disk and report success.
`DriveFolders.IsOnADisconnectedDrive` refuses either side when it lies in the mount path of one of the user's
drives and that letter is not connected. It asks `IsConnected`, not whether the drive is live: Windows brings an
idle remembered mapping back by itself when it is opened.

## Folder size map

Folder sizes draws the current folder's children as a squarified treemap (`Controls/TreemapLayout`,
`Controls/TreemapChart`) above the list. A list answers "which is biggest"; only an area chart answers
"how much bigger", and the one 80 GB folder among a hundred small ones is the reason anyone opens this
tool. Squarified (Bruls, Huizing, van Wijk) keeps the blocks close to square, so names fit and areas
are comparable; slice-and-dice gives slivers.

The map reads the same `FolderSizeRow`s as the list, so the two cannot disagree, and tapping a block
opens it exactly as tapping the row does. It draws at most 120 blocks: the rows are already sorted by
size, and the 121st folder of a big tree would be a few pixels. Those blocks then fill the area between
them, a small overstatement that is only visible on folders with hundreds of children. Loose files
are drawn in `TextFaint` and cannot be opened. Colours cycle through the five `Series` keys, so they
follow the theme; the label colour is `Surface`, which reads on every series colour in both themes.

## Duplicates

Files are grouped by size first (free: it comes from the listing). Then by a hash of the first
64 KiB, then by a full hash, so two large videos that differ only at the end cost two partial reads
and two full reads, while the common case of different sizes costs nothing. Zero-length files are
ignored: every empty file is a "duplicate" of every other, and removing them frees nothing.

`RemoveDuplicates` does not trust the scan. For each copy to delete it checks that the copy is still
inside the scanned folder, still has the kept file's length, and still hashes the same as the kept
file. A copy edited since the scan is skipped and counted as changed. Deletion is permanent:
the Recycle Bin does not apply to network shares, and pretending otherwise for local folders only
would make the same button mean two things.

## What is not here yet

- **Sync jobs are not in the vault.** They hold local paths, which rarely mean the same thing on
  another machine.
- **No bandwidth limit or parallel transfers.** Copies run one at a time through the OS's SMB/NFS
  client, which already saturates a home network. A limit would need a throttled stream for a
  problem no one has reported.
