# Storage alerts, history and Insights

Design rationale moved out of CLAUDE.md. Read before changing this area; update it when the reasoning changes.

## The low-space warning

`Settings.StorageAlertThresholdPercent` is free space, as a percentage of a volume, below
which Helix says something; 0 turns it off. A percentage rather than a byte figure because
one install commonly watches volumes orders of magnitude apart in size.

`GetStorageAlerts` measures through the same `IStorageProbe` the dashboard uses, so it
answers in **volumes, not drives** — thirteen shares of one pool are one thing running out
of room, and warning about it thirteen times would train the user to dismiss the warning.
`VolumeUsage` carries the letters that resolved to each volume so the warning can name the
drives. Only mounted drives are measured: an unmounted one has not run out of space, it
has not been asked.

`StorageAlertService` runs it on its own 15-minute timer — free space moves over days, and
each reading is a blocking call against a share — and remembers which volumes it has
already warned about, so a full pool is reported once rather than every quarter of an hour.
A volume that recovers is forgotten, so it can warn again months later.
"Recovers" means **measured and found fine**: `StorageAlertReport` carries every volume the
check measured alongside the alerts, and only those are eligible to be forgotten. A pool
whose drives were unmounted for one check, or whose probe ran past the timeout, is absent
from the alerts without having recovered, and forgetting it re-fired the warning. It starts a minute
after the dashboard does, because the drives are still being connected at that moment.

The same service records **storage history**: `RecordStorageSamples`, at most every six hours,
writes one `StorageSample` per volume per **UTC day** (the unique index is `(UserId, VolumeId,
Day)`; a later reading the same day updates the row) and prunes anything older than 400 days. It
probes on its own rather than reusing the alert check's reading, because the alert check returns
early when the threshold is 0 and history is wanted regardless; four probes a day is nothing.
A volume is its `VolumeId` — the total size, as the probe already keys it — so a volume that is
grown starts a new history, which is the honest answer.

`GetStorageForecasts` fits a least-squares line through the last 30 days of each volume
(`Core/Storage/StorageTrend`, via `Core/Storage/StorageForecaster`) and turns a falling one into days until full. It answers nothing
from fewer than three samples or less than a week of span, for a volume not measured in three
days, or past ten years. The dashboard's storage tile shows the **soonest** volume within a year
as one caption, with "(+N more)" when other volumes are also filling within the year. The tooltip lists every one
of them with its drives and daily rate. It used to name only the soonest, so a second pool
filling up was invisible until the first was dealt with. The tile refreshes on
`StorageSamplesRecordedMessage`.

**Filling soon.** The percentage warning fires when a volume is already low; on a large pool
10% can still be weeks of headroom or a single backup's worth. `GetFillingVolumes` reports volumes
the forecast puts **within 14 days** of full, and `StorageAlertService` warns about each once
(tray, falling back to the banner), after it has recorded the day's sample. It obeys the same
switch as the percentage warning: a threshold of 0 turns both off, since one setting for "tell me
about storage" is what users expect. A volume already warned about as low is not warned about
again as filling. It is forgotten by the same rule as the low-space warning — only when it
has a current forecast that no longer says two weeks — so a volume whose samples went stale
does not re-fire when they come back. It is a straight line on purpose: free space on a NAS moves in
steps (a backup, a deleted folder), and anything cleverer than a trend over a month would be
claiming a precision the data does not have.

A volume counts as having a forecast only when it has a trend. One sample after a long gap says nothing about when
the volume fills, and counting it forgot the warning and gave it again a week later.

## Insights

The **Insights** page (`Views/Insights`, route `insights`) shows what Helix already
recorded and had nowhere to show.

**Storage over time** is `GetStorageHistory` over the `StorageSample` rows the alert service
writes: one series per volume, oldest first, for 30 days, 90 days or a year. The chart plots
**used percent**, not free bytes, so volumes orders of magnitude apart share one scale and a
volume that was grown reads as a step rather than a cliff. The caption's trend is fitted over
the **last 30 days** whatever range is shown, the same window `GetStorageForecasts` uses, so
the page and the dashboard tile cannot disagree about when a pool fills; a year of history is
for looking at, not for extrapolating from. Volumes filling soonest come first. A volume
whose latest sample is older than `GetStorageForecasts.StaleAfterDays` keeps its series but
gets **no trend and no days-until-full**, exactly as the tile drops it: a volume that was
grown (new total size, so a new id) or whose drives stopped being sampled would otherwise
be forecast from days-old free space and sorted to the top as filling soonest.

The chart is `Controls/TrendChart`, with the percentage and the dates on its axes and each day's
figures on hover. Days are placed by **date**, not by position in the list, so a week Helix was not
running is a week wide; a gap of more than three days is bridged by a dotted line with nothing shaded
under it, since nobody measured there. A volume with a days-until-full figure continues as a dashed
`Warning` line from its last reading at the same fitted rate as the caption, until it is full or for a
third of the range shown, whichever comes first. The line is `Series1` and not the accent, which reads
as a fault in Crimson.

**When drives drop** is `GetDropPattern`: every drop of the past twelve weeks in a grid of weekday by
hour (`Controls/HeatmapChart`). A list of drops says how often; only the grid shows that they all fall
at three on a Tuesday morning, which is what points at a backup, a router restart or a disk going to
sleep. The window is whole weeks so that no weekday gets one more chance than another, and days and
hours are local. The weekday names come from `ScheduleText`, so they are in Helix's language and not the system's. The line under the grid names the worst hour only when it has at least
`MinimumPeak` drops and no other hour ties with it: two drops in the same hour are a coincidence. The
card is hidden while there are no drops. Each cell carries its number, so the shade is never the only
way to read it.

**Drive reliability** is `GetEstateReliability`: one audit-log read for the window rather than
a query per drive, grouped by drive id and summarized by `Core/Drives/ReliabilitySummary`,
which is the same code `GetDriveReliability` runs for the diagnosis sheet — so the page and the
sheet cannot count a drop differently. Only drives that dropped are listed; a list of thirteen
rows saying "no drops" buries the one that did.


## Units

Drive storage — the dashboard card's used/free/capacity figures, its legend, the total and each
drive row — is binary (1 TB = 1024⁴ bytes, `ByteText` / `StorageUsageHelper`), as Windows Explorer
shows it. The card's headline figures once went through `NasText.Bytes` (decimal) while its legend
used binary, so one 4 TB volume read "4.0 TB" and "3.6 TB" side by side. `NasText.Bytes` stays
decimal for the NAS monitor, which shows what the NAS itself reports.
