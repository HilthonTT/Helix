# NAS monitor

Design rationale for the NAS monitor (`Features/NasSystems`, `Infrastructure/NasSystems`,
`Views/NasSystems`). Read before changing this area; update it when the reasoning changes.

## Why a second connection to the NAS

Everything else Helix knows about a NAS comes through the mounts: free space as the share
reports it, and whether TCP 445 answers. That cannot say a disk is failing, a RAID pool is
degraded, the CPU is at 95 °C or a fan has stopped, and those are the things that lose data.
The NAS's own web interface knows all of them. The Home Assistant integrations for UGREEN
(`Tom-Bom-badil/home-assistant_ugreen-nas`), QNAP (`python-qnapstats`, behind HA's `qnap`
integration) and Synology (`hacf-fr/synologydsm-api`, behind HA's `synology_dsm`) showed which endpoints answer these questions without side effects. The
clients here follow them closely.

A `NasSystem` is **its own aggregate, not a field on `Drive`**: one NAS carries many drives,
and what it remembers (vendor, web port, an optional admin account) belongs to none of them.

## Detected from the drives, never added by hand

The first version had an **Add NAS** form asking for the address and a login, and users
rightly called it contradictory: their drives already know where the NAS is and how to sign
in to it. So `NasSystem`s are **created only by `DetectNasSystems`**:

- It takes the distinct `Drive.Host`s (case-insensitive) and probes each one not already
  known. `INasSystemClient.DetectAsync` asks every vendor client in parallel. QNAP answers
  `GET /cgi-bin/authLogin.cgi` with a `QDocRoot` on 443, 8081, 8080 or 80. UGREEN answers
  `POST /ugreen/v1/verify/check` with an `x-rsa-token` header (or a JSON `code`) on 9443 or
  9999. Synology answers `GET /webapi/query.cgi?api=SYNO.API.Info…&query=SYNO.API.Auth` with
  `success: true` and an `SYNO.API.Auth` entry on 5001 or 5000. A 5000 that redirects to HTTPS
  answers 301; redirects are off, so that reads as "answered, not accepted" and the 5001 probe
  wins. HTTPS ports come first in every list, so a NAS that offers both is signed in to over
  HTTPS. Each probe has a 3-second timeout.
- A host that **answered** as neither is remembered as **not a NAS for 30 minutes** in the
  singleton client, so the two-minute health sweep does not keep knocking on a Windows PC.
  A host where **nothing answered** (every port refused or timed out) is not remembered:
  silence says the box is away, not what it is, and remembering it kept a NAS off the page
  for half an hour after the laptop came home. **Search again** passes `Force` and skips
  the memory.

### Which address: the drive router's

The `NasSystem` is keyed on the drives' **home** address (`Drive.Host`), but it is not always
reached there. Away from home over Tailscale or a VPN the box answers only at the drive's
away address (`Drive.RemoteHost`), and the first detection probed `192.168.x` while the share
was mounted through `100.x`, so the NAS was never found. `NasRouting.AddressAsync` therefore
asks **`IDriveRouter`** (the only place that decides home vs. away, see `connectivity.md`) for
the route of the most recently connected drive on that host that has an away address, and
detection, status and power all use that address. A drive without an away address needs no
routing and its host is used as is. A route that fails falls back to the home address.
Sessions are keyed on the address, so moving between home and away signs in afresh.
- A known `NasSystem` whose host no longer has any drive is **removed**, and its session
  forgotten. Removing the last drive is how a NAS leaves the monitor. There is no delete.
- Detection runs when the page opens, at the start of every `NasHealthService` sweep, and
  after a drive is created, changed or deleted.
- **Every detection goes through `NasHealthService.DetectAsync`**, which runs one at a time.
  Each run is its own scope and `DbContext`, so two at once (the page opening during a sweep)
  both inserted the same new NAS, and later both deleted the same row, and the second delete
  threw `DbUpdateConcurrencyException`. Never call `DetectNasSystems` around that gate.
- Detection also keeps only **one `NasSystem` per host** (preferring one with its own account,
  then the oldest) and removes the rest, which repairs duplicates the race left behind.

### Credentials are borrowed

`NasCredentials.For` builds the candidate list for every request: the NAS's own account
first, if one was saved, then the username/password of each drive on that host, ordered by
`LastConnectedOnUtc` descending and de-duplicated. NFS drives carry no credentials and are
skipped. `NasSessions` tries them in order and caches the one that worked.

- An **address block** (`AddressBlocked`, Synology's error 407) is not a refusal: see the
  Synology section. It stops the loop and benches the whole address for 30 minutes.
- A **refusal** (`SignInRejected`, `TwoStepVerification`, or `ActionRefused`: the session
  opened but the status call was refused, typically a non-admin share user) **benches that
  credential for 30 minutes** and moves to the next. QNAP locks out an IP after a handful of
  failed sign-ins (its "IP access protection"), and retrying a known-bad password every two
  minutes would get the PC itself blocked from its shares. Anything else (unreachable,
  unexpected reply) stops the loop: the next account would fail the same way.
- A changed drive password changes the list, so the cached session (whose credential is no
  longer in it) is dropped. Sessions are also keyed on vendor, host, port and scheme.
- Only when no drive account will do does the user need to act: the error card offers
  **Use another account**, which stores an admin login on the `NasSystem`
  (`UpdateNasSystem`). An empty `Username`/`Password` on the entity means "use the drives'".
  The page also lets the detected port and HTTPS be corrected.
- Drive passwords are sent to the web interface of the **same host** the drive already
  signs in to. QNAP's sign-in is base64 rather than a challenge, which is why HTTPS ports
  are probed first.
- **No sign-in over plain HTTP until the user accepts it** (`NasApiErrors.NotEncrypted`). A 3-second
  HTTPS probe that timed out once used to record the NAS as HTTP for good, and every sweep then sent a
  drive password in the clear. `NasSystemClient` refuses such an endpoint before any vendor client sees
  it. Saving the sign-in settings with HTTPS off asks first and records `NasSystem.AllowsPlainHttp`.
  Until then every detection probes that NAS again and moves it to HTTPS once the same vendor answers
  there. NAS systems stored before this existed start out not accepted, so they ask once too.

## One client per vendor, one seam

`INasSystemClient` is a single implementation (`NasSystemClient`), registered outside
`AddPlatformServices()`: talking HTTP to a NAS is the same on both heads. It dispatches on
`NasVendor` to an internal `INasVendorClient` (`QnapClient`, `SynologyClient`, `UgreenClient`). The Application
layer only sees the vendor-neutral `NasSystemStatus` and the enums (`NasPoolState`,
`NasDiskState`, `NasDiskKind`). The vendor codes are translated in the parsers
(`QnapParser`, `SynologyParser`, `UgreenParser`), which are static and tested against sample replies.

Adding a vendor means a new `NasVendor` value (appended, since it is stored as an int), a
default port in `NasVendors.DefaultPort`, a vendor client with a `ProbeAsync` that recognises
its login page, an entry in `NasSystemClient`'s dictionary, a name in `NasSystemsViewModel.VendorName`,
the vendor in the `NasEmptyHint`/`NasHealthNone` strings and the website page, and parser tests.

### QNAP (QTS / QuTS hero)

- Sign-in is `POST /cgi-bin/authLogin.cgi` with `user` and `pwd` = base64 of the UTF-8
  password, and never as a GET. The client used to repeat a refused sign-in with the same parameters in
  the address, as `qnapstats` does, which put the password in the NAS's web log and spent two of the few
  attempts QNAP allows before it blocks an address. *To verify on old firmware*: that it reads the form.
  If some does not, its sign-in now reads as refused. The session
  id is `QDocRoot/authSid` and goes on every later request as `&sid=`. `need_2sv=1` is
  reported as `NasApi.TwoStepVerification`: Helix cannot complete a 2-step login and does not
  try.
- `authPassed=0` in any reply means the session expired. The client drops the sid, signs in
  again and retries **once**. If the fresh session is refused too, the account may not read
  the status, and it is benched like a rejected password.
- Readings: `manaRequest.cgi?subfunc=sysinfo&hd=no&multicpu=1` (required; CPU, memory in
  MiB, temperatures, uptime, `sysfan{n}` with `sysfan{n}_stat=-1` as a fan alert),
  `qsmart.cgi?func=all_hd_data` (disks: `Health`, `Temperature/oC`, `Capacity`),
  `chartReq.cgi?chart_func=disk_usage…` (volumes; entries missing from `volumeList` are
  system-reserved and skipped), and `chartReq.cgi?chart_func=QSM40bandwidth`, falling back to
  `chart_func=bandwidth` for firmware before 4.5.4. The `rx`/`tx` counters are divided by 5,
  as `qnapstats` does. The bandwidth chart samples over 5 seconds.
- QNAP's status API has **no RAID state per volume**. `volumeStat`/`volumeStatus` is read
  when present and mapped by keyword. Otherwise a QNAP pool's state is `Unknown`, and only the
  space rule applies to it. Unknown is never reported as a problem.
- Restart and shut down are `sys/sysRequest.cgi?subfunc=power_mgmt&apply=restart|shutdown`.
  `qnapstats` has no power calls, so this endpoint comes from community scripts. A NAS that
  ignores it shows no error.

### UGREEN (UGOS Pro)

- Sign-in fetches an RSA public key from the `x-rsa-token` header of
  `POST /ugreen/v1/verify/check`. It is base64 DER, or PEM, so both are accepted. The password
  is encrypted with PKCS#1 v1.5 and sent to `/ugreen/v1/verify/login`. The token is
  `data.token` and goes on every request as `token=`. Reply `code` 1024 means it expired:
  sign in again and retry once.
- Pool status codes (0 normal … 14 waiting for sync) and disk status codes (1 normal …
  5 locked) are mapped in `UgreenParser`. Disk temperature comes from
  `taskmgr/stat/get_all` at `disk.series[i+1]`, and sleep from the temperature-monitoring
  component.
- **SMART is not read.** The reference integration removed its SMART sensors because those
  calls kept disks from sleeping, and a monitor that stops a NAS spinning down is worse than
  one that does not see reallocated sectors. UGOS's own disk `status` already reflects SMART.

### Synology (DSM)

- **Discovery first.** DSM does not fix where an API lives: `SYNO.API.Info` (`query.cgi`,
  `query=all`) maps each API name to a `path` and a `minVersion`/`maxVersion`. The client caches
  that map per NAS id and address, and `Forget` clears it. Each call uses
  `min(maxVersion, the version the parser was written for)`; an API that is missing, or whose
  `minVersion` is above that cap, is unavailable: an optional reading comes back empty, the
  required one is `UnexpectedResponse`, a power action is `NotSupported`.
- **Sign-in** is `SYNO.API.Auth` `method=login` with `format=sid`, sent as a **POST form**, so the
  password never sits in a URL (DSM, proxies and debug output log URLs). Only if DSM answers 101
  or 103 (it did not read the body) is it repeated as a GET. Helix sends no
  `enable_device_token`, `otp_code` or `device_name`: it does not do 2-step sign-in and must not
  register itself as a trusted device. The sid goes on every request as `_sid=`; no cookie and no
  `SynoToken` is needed when it is passed explicitly. Logout on `Forget` is not sent:
  `NasSessions` does not hand out the cached sid, and DSM expires idle sessions anyway.
- **Success is the `success` field**, not the HTTP status (DSM answers 200 either way). The codes
  live in `SynologyParser`: sign-in 400/401/408–411 → `SignInRejected`, 402 → `ActionRefused`,
  403/404/406 → `TwoStepVerification`, 407 → `AddressBlocked`; requests 105/160 → `ActionRefused`,
  102–104 → unavailable, 106/107/119 → the session expired (drop, sign in again, retry once; a
  second expiry benches the credential like QNAP's).
- **Auto Block (407).** DSM blocks an address after N failed sign-ins (10 in 5 minutes by
  default, often stricter). Unlike a wrong password, every further attempt from this PC is
  pointless and may extend the block, and trying the next drive account counts as an attempt too.
  So `NasSessions` treats `AddressBlocked` as **not** a refusal (the credential loop stops) and
  benches the **whole address** for `RejectionLifetime`, so the two-minute sweep does not keep
  knocking. `Forget` clears it, so **Search again** after unblocking works at once. The banner
  names DSM 7's *Control Panel → Security → Protection → Allow/Block List*; the error itself is
  vendor-neutral.
- **Utilization is the required reading** (`SYNO.Core.System.Utilization/get`), because it is
  admin-only: a share account signs in but gets 105 there, which surfaces as `ActionRefused`, so
  the credential is benched and the next drive account tried, exactly like UGREEN's
  `machine/common`. Only the required reading benches on 105. An optional one (UPS, firmware
  check) refused to an admin just comes back empty, so one locked-down API cannot bench a
  working account every sweep. QNAP (`sysinfoReq`) and UGREEN (`machine/common`) follow the
  same rule through `RequestAsync(required: true)`: before, a 401/403 on any optional reading
  (SMART summary, firmware check, pools) benched the account that had just passed, and the
  parallel optional calls then signed in with the next drive account, which on QNAP counts
  toward the IP lockout. A session that expires twice in a row still benches on any reading. *To verify on a real DSM*: that a non-admin really gets 105 on
  Utilization; if it does not, `SYNO.Storage.CGI.Storage` becomes the required reading.
- Optional readings, in parallel: `SYNO.DSM.Info/getinfo` (model, serial, `version_string`,
  `uptime` in seconds, `temperature`), `SYNO.Core.System/info` (CPU vendor/family/series, and
  fallbacks: `firmware_ver`, `sys_temp`, `up_time` as `h:mm:ss` with hours past 24),
  `SYNO.Storage.CGI.Storage/load_info` (sent with `action=load_info` too: the storage handler
  reads `action`), `SYNO.DSM.Network/list` (`hostname`), `SYNO.Core.ExternalDevice.UPS/get` and
  `SYNO.Core.Upgrade.Server/check` (cached six hours: it asks Synology's servers).
- CPU is `user_load + system_load + other_load`, clamped to 100. Memory figures are **KiB**
  (`total_real`, `avail_real`) and are multiplied by 1024. Network is the `device == "total"`
  entry. Every number may arrive as a string, so all go through `NasValues`.
- **Volumes, not storage pools.** A Synology storage pool's `used` is the space *allocated to
  volumes*, usually about 100 %, so mapping pools to `NasPool` raised the "pool ≥ 97 % used"
  critical issue on almost every Synology. The fill level that matters is the volume's, so one
  `NasPool` is built **per volume** (`/volume1` → `Volume 1`). Its parent pool is the one whose
  `id` is the volume's `pool_path`, or whose `deploy_path` / `pool_child[].id` is the volume's
  `id` (the reference library's link). The level is the pool's `desc`, else a prettified
  `device_type` (`shr_with_2_disk_protect` → `SHR-2`, `raid_5` → `RAID 5`). The state is the
  worse of the volume's and the pool's, by keyword, and `disk_failure_number > 0` raises a
  normal or busy result to at least degraded. A pool with no volume is skipped.
- **Disks** map `status` and the cached `smart_status` field of `load_info` by keyword, worst wins
  (failure > critical > warning > locked > normal), plus a warning for
  `exceed_bad_sector_thr`/`below_remain_life_thr`. Unused and uninitialized disks are normal.
  `diskType` NVMe/M.2 or an `nvme…` id is M.2; a `usb`/`esata` container is external, an
  `ebox` (expansion unit) is not. Models are trimmed (DSM pads them). Power-on hours and sleep
  are left empty: only SMART has the first, and nothing verified marks the second.
- **No SMART.** Nothing under `SYNO.Storage.CGI.Smart`, no disk SMART or test methods: they spin
  disks up. Reading `smart_status` from `load_info` is the NAS's own cached verdict.
- **No CPU temperature.** DSM reports one system temperature; it is shown as the system
  temperature. *To verify*: that it stays under the 60 °C system rule on a busy box.
- **Fans are not read.** `SYNO.Core.Hardware.RemoteFanStatus` has no documented reply shape and
  the reference library does not call it, so a guessed mapping could invent fan faults. The
  section stays empty until a captured reply shows a real fault flag.
- **UPS** is mapped only when the reply carries a `model` or `charge` and `usb_ups_connect` is not
  false. *To verify* against replies with and without a UPS.
- Restart and shut down are `SYNO.Core.System` `reboot`/`shutdown`, which exist only in
  **version 1**, so that version is required exactly. A connection dropped mid-reply stays
  `Unreachable`.
- *Still to verify on a real DSM 7.2*: whether polling `load_info` keeps hibernating disks awake
  (if so, cache Storage for ten minutes like firmware); whether POST sign-in works for accounts
  DSM wants to use `SYNO.API.Encryption`; and a captured DSM 7 `load_info` reply to replace the
  hand-written test fixture.

Discovery (`query.cgi`) needs no sign-in, so a 401 or 403 there is an unexpected reply, never `ActionRefused`. As a
refusal it benched no credential, and the retry in `GetStatusAsync` never ended.

### Shared behaviour

- **Certificates are trusted on first use, then held to it.** All three ship self-signed
  certificates on their admin ports, and a monitor that refuses them is a monitor nobody switches
  HTTPS on for. But the sign-in carries a drive password, and accepting *any* certificate every time
  let whatever answered on that address collect it. So the first certificate seen is remembered
  (`NasSystem.TrustedCertificates`, SHA-256 per `host:port`, because the away address may show
  another one), and a different one is refused during the TLS handshake, before a byte of HTTP is
  sent. The error card then offers **Trust new certificate** with the fingerprint
  (`TrustNasCertificate`).
  - It is recorded only after a status read succeeded (`NasCertificateTrust`). `NasCertificates`
    holds the same answer in memory in between.
  - A certificate that validates against an authority is accepted even when it differs, or a Let's
    Encrypt renewal would raise the alarm every two months. A self-signed one after it is refused.
  - The check lives in `ConnectCallback`, not `SslOptions`, whose callback is not told the port.
    That is why the proxy is off: through one, the callback would connect to the proxy instead.
  - Probing trusts nothing and records nothing, so a probe closes its connection. Left in the pool,
    a sign-in could reuse a connection nobody had checked.
  - The first contact itself is not protected. That is the limit of trust on first use. Cookies and redirects are
  off: the session token travels explicitly, and a redirect to a captive portal must not
  carry it.
- **Replies are untrusted until proven otherwise**: detection reads whatever answers on a drive's
  host before anybody signed in. A body is capped at 16 MB (`NasHttp.MaxReplyBytes`, measured after
  decompression, so a small compressed bomb is stopped too; `HttpClient` allows 2 GB by default),
  `QnapParser.Load` ignores a DTD so a server cannot define entities that expand, and
  `UgreenClient.Encrypt` refuses an RSA key under 1024 bits and gives up quietly on one too small for
  the password, which used to throw out of the whole health check.
- Every request has its own 12-second timeout, linked to the caller's token. A timeout is
  `NasApi.Unreachable`. A caller's own cancellation stays a cancellation.
- Only the first reading of each vendor is **required** (QNAP `sysinfo`, UGREEN
  `machine/common`, Synology `SYNO.Core.System.Utilization`). The others are optional and fetched in parallel. A firmware without one
  of them shows that section empty rather than failing the whole status.
- The firmware-update check is cached for **six hours** per NAS, because QNAP's
  `firm_update` asks QNAP's servers each time.
- Sessions are cached per NAS id, keyed on the address and the credential, so a new port or
  password starts a new session. `UpdateNasSystem` and detection's removals also call
  `Forget`. Sign-ins are serialized per NAS, so parallel readings don't each open a session.
- `NasEndpoint.ToString` and `NasCredential.ToString` leave out the host and the
  credentials. Log lines name the vendor and the error code only, the same rule as for drives.

A reply with a charset .NET does not know makes `ReadAsStringAsync` throw `InvalidOperationException`. The probe reads
it as "answered, not a NAS" and the clients as an unexpected reply; uncaught, one odd web page ended the check for every NAS.

## Health rules

`Core/NasSystems/NasHealth` turns a status into `NasIssue`s, and the page, the dashboard card
and the alerts all use it, so they cannot disagree:

| Issue | Severity |
|---|---|
| pool degraded / corrupted | critical |
| pool warning / rebuilding | warning |
| pool ≥ 90 % used (≥ 97 % critical) | warning |
| disk failing / critical | critical |
| disk warning | warning |
| disk ≥ 55 °C (≥ 62 °C critical) | warning |
| CPU ≥ 85 °C (≥ 95 °C critical) | warning |
| system ≥ 60 °C | warning |
| fan reporting a fault | warning |

The disk limits are deliberately below drive vendors' 60–70 °C maximums: sustained heat
shortens drive life long before it trips anything. A stopped fan is **not** an issue by
itself. Quiet modes stop fans on purpose, so only a fan the NAS itself marks as faulty counts.
The pool-space rule is separate from `StorageAlertService`'s free-space threshold. That one
measures through the mounts and is off when its setting is 0. This one is the pool as the NAS
sees it, including space no share exposes.

## Polling

- **The NAS page** polls every 5 seconds while it is visible and stops in `OnDisappearing`.
  Polling starts only after the first load, and only if the page is still visible then:
  leaving while detection was still running used to start a poller nothing ever stopped.
  It keeps the last 60 samples (5 minutes) of CPU and memory for its two charts. They are
  kept in memory and never stored. A selection change discards any reply already in flight.
- **`NasHealthService`** is the only poller for everything else. It checks every
  2 minutes (first check 5 s after the dashboard starts the session's services) and publishes
  `NasHealthChangedMessage`. The dashboard card displays the latest reading and asks for a
  fresh one only if the last is over 30 seconds old. This is the `EstateStatus` /
  `StorageAlertService` split: one sweep, several readers.
- New issues are announced **once** through the tray balloon, falling back to the banner
  (an error banner for critical ones). An issue is forgotten only when its NAS was
  **reachable and no longer reports it**, so an unreachable NAS does not re-fire every issue
  when it comes back. This is the "measured and found fine" rule from `storage.md`.
  The service remembers the highest severity it announced for each issue, so an issue that
  **escalates** (a pool from 92 % to 98 %, a disk from 57 °C to 64 °C) is announced again as
  critical. One that falls back and rises again is not, so a reading hovering at a limit
  does not alert every two minutes.
  Unreachability itself is not alerted: the drive watchdog already reports a NAS that went
  away.
- The service stops with the others on sign-out and on sign-out from the lock screen. It
  keeps running behind the lock screen, like the watchdog.

A check asked for while one is running (a drive was added, a NAS changed) runs once more afterwards, because the running
one may already have read the drives. The first check of a session asks the same way: one left over from the session before can
still be waiting for a slow NAS, and giving way to it left the dashboard with the last account's figures for two minutes.

## Power actions

Restart and shut down are questions, so they go through `DisplayAlertAsync`, and the result
is a `Notifier` banner, as `notifications.md` requires. They hold **no**
`IDriveMonitor.Suppress` handle. The drives really do drop when the NAS goes down, and the
watchdog's reconnect is exactly what should bring them back after a restart.
