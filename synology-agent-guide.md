# Agent brief: add Synology DSM to the Helix NAS monitor

**Repo:** `HilthonTT/Helix` (written against `main` at `8ac6681`, release 2.5.1)
**Goal:** a Synology NAS behind the user's drives shows up on the **NAS** page and the dashboard's **NAS health** card, exactly like QNAP and UGREEN do today: detected automatically, signed in with the drives' credentials, with CPU, memory, network, temperatures, volumes, disks, firmware, UPS, restart and shut down.
**Target:** DSM 7.x first. DSM 6.2 should work if the same APIs answer. DSM 5 is out of scope.

---

## 0. Before you write anything

1. Read `CLAUDE.md` at the repo root. It is the rulebook. The rules that bite here:
   - **No comments in code** (`//`, `///`, XAML comments). Reasoning goes in `docs/design/`.
   - Namespaces mirror folders. Architecture tests enforce it.
   - Every UI string lives in `AppResources` in **all six** languages (`en`, `de`, `fr`, `id`, `ja`, `nl`).
   - A new `Error` code needs an `Error_<Code>` key in all six `.resx` files (`ErrorResourceTests` enforces it).
   - Logs never contain hosts, user names, passwords, sids or share names.
   - **Never read SMART endpoints.** They keep disks awake.
   - Append new `NasVendor` values. They are stored as int.
2. Read `docs/design/nas-monitor.md` in full. Synology must behave like the two existing vendors in every respect it describes: detection, borrowed credentials, benching refused credentials for 30 minutes, the 12 s request timeout, required vs optional readings, the 6 h firmware cache, power actions.
3. Read these files. They are the pattern to copy:
   - `src/Helix.Infrastructure/NasSystems/UgreenClient.cs`: the JSON client. **Model `SynologyClient` on it.**
   - `src/Helix.Infrastructure/NasSystems/UgreenParser.cs`: static parser with `At(...)` / `Text(...)` helpers.
   - `src/Helix.Infrastructure/NasSystems/NasSessions.cs`, `NasHttp.cs`, `NasValues.cs`, `NasSystemClient.cs`.
   - `src/Helix.Application/Abstractions/NasSystems/*`: the vendor-neutral output (`NasSystemStatus`, `NasPool`, `NasDisk`, …).
   - `tests/Infrastructure.UnitTests/NasSystems/QnapClientTests.cs` and `UgreenParserTests.cs`: the test style.
4. Reference implementation for DSM endpoints and reply shapes: **`hacf-fr/synologydsm-api`** (the library behind Home Assistant's Synology integration). Its `tests/api_data/` folder has real DSM 6 and 7 replies. Read it the way the QNAP/UGREEN clients read `python-qnapstats` and the UGREEN HA integration.

---

## 1. How the DSM Web API works

Every call is:

```
{scheme}://{host}:{port}/webapi/{path}?api={API}&version={n}&method={m}[&params…]&_sid={sid}
```

- `path` is **not fixed**. Get it from `SYNO.API.Info`. On DSM 7 it is almost always `entry.cgi`, but do not hardcode it.
- Every reply is JSON: `{"success": true, "data": {…}}` or `{"success": false, "error": {"code": 105}}`. HTTP status is 200 in both cases. **Success is decided by the `success` field, not the HTTP status.**
- The session id travels as the `_sid` query parameter. No cookies (the shared `HttpClient` has cookies off on purpose), and no `SynoToken` is needed when `_sid` is passed explicitly. The reference library has `enable_syno_token` commented out.

### 1.1 API discovery (once per session)

```
GET /webapi/query.cgi?api=SYNO.API.Info&version=1&method=query&query=all
```

Reply: `data` is a map of `"SYNO.X.Y": { "path": "entry.cgi", "minVersion": 1, "maxVersion": 7 }`.

- Cache this map per NAS id next to the session. Clear it in `Forget(id)` and whenever the session is dropped for a new address.
- For each call, use `version = min(maxVersion, the version you coded against)` (table in §3). If the API is missing from the map, treat that reading as **unavailable** (optional → empty section; required → `NasApi.UnexpectedResponse`).

### 1.2 Sign in

```
POST /webapi/{auth path}
Content-Type: application/x-www-form-urlencoded

api=SYNO.API.Auth&version={min(maxVersion,6)}&method=login&account={user}&passwd={password}&format=sid
```

- **Use POST with a form body**, so the password never sits in a URL (DSM, proxies and Helix's own debug output can log URLs). If DSM answers error 101/103 to the POST, fall back to the same parameters as a GET, as `QnapClient` does.
- Do **not** send `enable_device_token`, `otp_code` or `device_name`. Helix does not do 2-step sign-in and must not register itself as a trusted device.
- Success: `data.sid`. That string is `NasSession.Token`.
- Optional: on `Forget`, send `method=logout` for the cached sid, best effort, ignoring errors.

### 1.3 Error codes → Helix errors

| DSM code | Meaning | Map to |
|---|---|---|
| Auth 400 | wrong user or password | `NasApiErrors.SignInRejected` |
| Auth 401 | guest or disabled account | `SignInRejected` |
| Auth 402 | permission denied | `ActionRefused` |
| Auth 403, 404, 406 | 2-step code required / failed / enforced | `TwoStepVerification` |
| Auth 407 | **this IP is auto-blocked** | **new** `NasApiErrors.AddressBlocked` (see §5.3) |
| Auth 408, 409, 410 | password expired / must change | `SignInRejected` |
| Auth 411 | account locked | `SignInRejected` |
| 105, 160 | insufficient privilege (non-admin) | `ActionRefused` |
| 106, 107, 119 | session timed out / kicked by duplicate login / sid unknown | **session expired**: drop and retry once (§5.2) |
| 102, 103, 104 | API, method or version not available | optional reading → `null`; required → `UnexpectedResponse` |
| anything else | | `UnexpectedResponse` |
| HTTP 401/403 | | `ActionRefused` |
| other non-2xx, unparsable JSON | | `UnexpectedResponse` |
| timeout / `HttpRequestException` | | `Unreachable` |

Put the codes in `SynologyParser` as named constants (`SessionExpiredCodes`, `PrivilegeCodes`, …). **Only the parser knows vendor codes** (CLAUDE.md).

---

## 2. Files to add and change

| File | Change |
|---|---|
| `src/Helix.Domain/NasSystems/NasVendor.cs` | Append `Synology = 2`. Never renumber. |
| `src/Helix.Domain/NasSystems/NasVendors.cs` | `SynologyHttpPort = 5000`, `SynologyHttpsPort = 5001`, add the arm to `DefaultPort`. |
| `src/Helix.Infrastructure/NasSystems/SynologyClient.cs` | **New.** `internal sealed class SynologyClient(HttpClient http, ILogger<SynologyClient> logger) : INasVendorClient`. |
| `src/Helix.Infrastructure/NasSystems/SynologyParser.cs` | **New.** `internal static partial class SynologyParser`: all JSON → `NasSystemStatus` mapping, all code tables. |
| `src/Helix.Infrastructure/NasSystems/NasSystemClient.cs` | Add `[NasVendor.Synology] = new SynologyClient(http, loggerFactory.CreateLogger<SynologyClient>())`. |
| `src/Helix.Application/Abstractions/NasSystems/NasApiErrors.cs` | Add `AddressBlocked` (§5.3). |
| `src/Helix.Infrastructure/NasSystems/NasSessions.cs` | Handle `AddressBlocked` (§5.3). |
| `src/Helix.App/ViewModels/NasSystems/NasSystemsViewModel.cs` | `VendorName`: `NasVendor.Synology => "Synology"`. |
| `src/Helix.App/Resources/Languages/AppResources*.resx` (×6) | Update `NasEmptyHint` and `NasHealthNone` ("QNAP or UGREEN" → "QNAP, Synology or UGREEN"); add `Error_NasApi_AddressBlocked`. |
| `tests/Infrastructure.UnitTests/NasSystems/SynologyParserTests.cs` | **New.** |
| `tests/Infrastructure.UnitTests/NasSystems/SynologyClientTests.cs` | **New**, modelled on `QnapClientTests` (its `RoutedHandler`). |
| `tests/Infrastructure.UnitTests/NasSystems/NasSessionsTests.cs` (or the existing place sessions are tested) | `AddressBlocked` behaviour. |
| `docs/design/nas-monitor.md` | New `### Synology (DSM)` section; update the detection paragraph ("QNAP answers… UGREEN answers…") and the vendor list. |
| `CLAUDE.md` | NAS monitor block: `(QnapClient, UgreenClient)` → `(QnapClient, SynologyClient, UgreenClient)`. |
| `website/app/docs/nas-monitor/page.mdx` | Supported systems, default ports (5000 / 5001), "No NAS found" ports list. |
| `CHANGELOG.md` | Entry under `## [Unreleased]` → `### Added`. |

No database migration is needed: `NasVendor` is already an int column.

---

## 3. Endpoints to call

All are GET unless noted. Versions are the ones to cap at; still use `min(maxVersion, cap)` from §1.1.

| Reading | API / method | Cap | Required? | Used for |
|---|---|---|---|---|
| Utilization | `SYNO.Core.System.Utilization` / `get` | 1 | **required** | CPU %, memory, network rates |
| DSM info | `SYNO.DSM.Info` / `getinfo` | 2 | optional | model, serial, DSM version, uptime, system temperature |
| System info | `SYNO.Core.System` / `info` | 3 | optional | CPU model (`cpu_vendor` `cpu_family` `cpu_series`), fallback `sys_temp`, `up_time` |
| Storage | `SYNO.Storage.CGI.Storage` / `load_info` | 1 | optional | pools, volumes, disks. **Also send `action=load_info`**: DSM's storage handler reads `action`, not only `method` (the reference library does both). |
| Hostname | `SYNO.DSM.Network` / `list` | 2 | optional | `DeviceName` ← `data.hostname` |
| UPS | `SYNO.Core.ExternalDevice.UPS` / `get` | 1 | optional | `NasUps` (**VERIFY** field names, §8) |
| Fans | `SYNO.Core.Hardware.RemoteFanStatus` / `get` | 1 | optional | `NasFan.HasAlert` (**VERIFY**, §8) |
| Firmware | `SYNO.Core.Upgrade.Server` / `check` | 2 | optional, **6 h cache** | `NasFirmware.AvailableVersion` |
| Restart | `SYNO.Core.System` / `reboot` | **1 exactly** | n/a | power |
| Shut down | `SYNO.Core.System` / `shutdown` | **1 exactly** | n/a | power |

**Why Utilization is the required reading:** it is the admin-only one. A non-admin share account signs in fine but gets error 105 there, which must surface as `ActionRefused` so `NasSessions` benches that credential and tries the next drive account, and the page offers **Use another account**. That is the same loop `UgreenClient.GetStatusAsync` runs around `machine/common`. **VERIFY** on a real DSM with a non-admin user that Utilization returns 105. If `SYNO.DSM.Info` is also refused, fine. If Utilization is *allowed* for non-admins, pick `SYNO.Storage.CGI.Storage` as the required one instead and say so in the design doc.

**Never call:** anything under `SYNO.Storage.CGI.Smart`, `SYNO.Core.Storage.Disk` SMART methods, `SYNO.Storage.CGI.HddMan` tests, or disk-test methods. They spin disks up. `load_info` returns a cached `smart_status` field; reading that field is fine.

Fetch the required reading first, then all optional ones in parallel with `Task.WhenAll`, exactly as `UgreenClient.GetStatusAsync` does.

---

## 4. Field mapping (`SynologyParser.Parse`)

Signature, by analogy with UGREEN:

```csharp
public static NasSystemStatus Parse(
    JsonElement utilization,
    JsonElement? dsmInfo,
    JsonElement? systemInfo,
    JsonElement? storage,
    JsonElement? network,
    JsonElement? ups,
    JsonElement? fans,
    NasFirmware? firmware)
```

Every number may arrive as a JSON number **or a string** (sizes are strings: `"38378964738048"`). Read through `Text(...)` + `NasValues.Number/Whole/Int` like UGREEN does. Never `GetInt64()` directly.

### 4.1 System

| `NasSystemStatus` | Source |
|---|---|
| `Model` | `dsmInfo.model`, else `systemInfo.model` |
| `Serial` | `dsmInfo.serial`, else `systemInfo.serial` |
| `OsVersion` | `dsmInfo.version_string` (e.g. `DSM 7.2.2-72806 Update 3`), else `systemInfo.firmware_ver` |
| `DeviceName` | `network.hostname` |
| `CpuModel` | join non-empty `systemInfo.cpu_vendor`, `cpu_family`, `cpu_series` with spaces |
| `Uptime` | `dsmInfo.uptime` (seconds). Fallback `systemInfo.up_time` is `"h:mm:ss"` with hours possibly > 24 → parse by hand. |
| `CpuPercent` | `utilization.cpu.user_load + system_load + other_load` (each 0–100). Clamp to 0–100. |
| `CpuTemperatureCelsius` | `null`. DSM does not report CPU temperature separately. |
| `SystemTemperatureCelsius` | `dsmInfo.temperature`, else `systemInfo.sys_temp` (both °C, `NasValues.Positive`) |
| `MemoryPercent` | `utilization.memory.real_usage` |
| `MemoryTotalBytes` | `utilization.memory.total_real × 1024` (**KiB**) |
| `MemoryUsedBytes` | `(total_real − avail_real) × 1024` |
| `DownloadBytesPerSecond` | `utilization.network[]` entry with `device == "total"` → `rx` (bytes/s) |
| `UploadBytesPerSecond` | same entry → `tx` |
| `Firmware` | `firmware` if fetched, else `new NasFirmware(OsVersion, null)` |

Sample (`SYNO.Core.System.Utilization`, trimmed from the reference fixtures):

```json
{ "success": true, "data": {
  "cpu": { "device": "System", "user_load": 4, "system_load": 2, "other_load": 3 },
  "memory": { "device": "Memory", "real_usage": 24, "total_real": 3867268, "avail_real": 156188 },
  "network": [ { "device": "total", "rx": 109549, "tx": 45097 }, { "device": "eth0", "rx": 109549, "tx": 45097 } ]
} }
```

### 4.2 Pools: use **volumes**, not storage pools

> ⚠️ **The trap.** A Synology *storage pool*'s `size.used` is space **allocated to volumes**, which is usually ~100 % of the pool. Mapping pools straight to `NasPool` would raise the "pool ≥ 97 % used" **critical** issue on almost every Synology. The filesystem fill level lives on the **volume**.

Build one `NasPool` **per volume** in `storage.volumes[]`:

| `NasPool` | Source |
|---|---|
| `Name` | `vol_path` (`/volume1`) → `Volume 1`. Fallback `"Volume " + num_id`, else `id`. Do not localize in the parser; the existing vendors return raw names too. |
| `Level` | the parent pool's `desc` (`SHR-2`, `RAID 5`, …). Parent = `storagePools[]` whose `id == volume.pool_path`. Fallback: prettify `device_type` (`shr_with_2_disk_protect` → `SHR-2`, `shr_with_1_disk_protect` → `SHR`, `shr_without_disk_protect` → `SHR (no protection)`, `raid_5` → `RAID 5`, `basic` → `Basic`). |
| `State` | **worse** of the volume's `status` and its parent pool's `status`, via §4.4 |
| `TotalBytes` | `volume.size.total` |
| `UsedBytes` | `volume.size.used` |
| `DiskCount` | parent pool `disks[]` length; `null` if no parent |

If `volumes` is empty but `storagePools` is not (a pool with no volume yet), skip them. There is nothing a user stores there.

### 4.3 Disks

One `NasDisk` per `storage.disks[]`:

| `NasDisk` | Source |
|---|---|
| `Slot` | `name` (`Drive 1`, `Drive 2 (DX513-1)` for an expansion unit) |
| `Model` | `model`, **trimmed** (DSM pads it with spaces: `"WD40EFRX-68N32N0        "`) |
| `Serial` | `serial` |
| `SizeBytes` | `size_total` (string) |
| `TemperatureCelsius` | `temp` (`NasValues.Positive`) |
| `Kind` | `diskType` contains `NVMe`/`M.2`, or `id` starts with `nvme` → `M2`; else `container.type` is `usb`/`esata` → `External`; else `isSsd == true` → `Ssd`; else `Hdd`. An `ebox` (expansion unit) is **not** External. |
| `State` | worst of: `status` (§4.4 disk table), `smart_status` (§4.4), and `Warning` if `exceed_bad_sector_thr == true` or `below_remain_life_thr == true` |
| `PowerOnHours` | `null`. Only SMART has it, and SMART is off limits. |
| `IsSleeping` | `null` unless §8 verification finds a field that says so. Never guess from `temp`. |

### 4.4 State tables

Match **case-insensitively by keyword**, the way the QNAP parser handles `volumeStat`. Unknown text → `Unknown`, which is never reported as a problem.

**Volume / pool `status` → `NasPoolState`**

| Contains | State |
|---|---|
| `normal` | `Normal` |
| `crash` | `Corrupted` |
| `degrad` | `Degraded` |
| `repair`, `rebuild`, `resync` | `Rebuilding` |
| `attention`, `warn`, `read_only`, `readonly` | `Warning` |
| `expand`, `migrat`, `scrub`, `parity`, `background`, `creating`, `deploy`, `convert` | `Busy` |

Then: `disk_failure_number > 0` raises a `Normal`/`Busy` result to at least `Degraded`.

**Disk `status` → `NasDiskState`**

| Contains | State |
|---|---|
| `normal`, `initialized`, `not_use`, `not_init` | `Normal` (an unused disk is not a problem) |
| `crash`, `fail`, `system_partition_failed` | `Failure` |
| `warn`, `attention` | `Warning` |
| `locked` | `Locked` |

**Disk `smart_status` → `NasDiskState`**

| Value | State |
|---|---|
| `normal`, `safe` | `Normal` |
| `attention`, `warning` | `Warning` |
| `abnormal`, `failing`, `damage` | `Critical` |
| empty / missing | no contribution |

Worst wins: `Failure > Critical > Warning > Locked > Normal > Unknown`. Write a `Worse(a, b)` helper in the parser and test it.

### 4.5 Firmware

`SYNO.Core.Upgrade.Server/check` → `data.update` (fall back to `data` itself if `update` is absent):
- `available == true` → `new NasFirmware(installed, update.version)`
- otherwise → `new NasFirmware(installed, null)`

`installed` is the `OsVersion` from §4.1. `version` looks like `DSM 7.2.2-72806 Update 3`, the same form as `version_string`, so `NasFirmware.UpdateAvailable`'s string compare works. **Cache 6 hours** through `NasSessions.FirmwareIsFresh/RememberFirmware`, exactly like `UgreenClient.FirmwareAsync`: this call reaches Synology's servers.

---

## 5. `SynologyClient` behaviour

### 5.1 Detection (`ProbeAsync`)

```csharp
private static readonly (bool UseHttps, int Port)[] ProbePorts =
    [(true, NasVendors.SynologyHttpsPort), (false, NasVendors.SynologyHttpPort)];
```

Request: `GET webapi/query.cgi?api=SYNO.API.Info&version=1&method=query&query=SYNO.API.Auth`
Accept when the body parses as a JSON object with `success == true` and `data` containing the key `SYNO.API.Auth`.
Use `NasHttp.ProbeAsync`, which already handles the 3 s timeout, HTTPS-first ordering and the `Answered` flag. Port 5000 with "redirect HTTP to HTTPS" on answers 301. Redirects are off, so that reads as "answered, not accepted", and the 5001 probe wins. That is correct.

### 5.2 Requests and expiry

A private `RequestAsync(endpoint, api, method, IReadOnlyDictionary<string,string>? extra, ct, requireData = true)` that mirrors `UgreenClient.RequestAsync`:

1. Get the session through `_sessions.SessionAsync(endpoint, LoginAsync, ct)`.
2. Look up `path`/`version` in the cached API map (§1.1). Missing → `NotSupported` for power, `null` for optional readings.
3. Build the query with `Uri.EscapeDataString` on every value. Append `_sid`.
4. Parse. On `success == false`:
   - expired codes (106, 107, 119): first attempt → `_sessions.Drop` and loop; second → `_sessions.Refuse` and return `ActionRefused`.
   - privilege codes → `_sessions.Refuse(endpoint, session)` and return `ActionRefused`.
   - else map per §1.3.
5. On `success == true` and `requireData`: `data` must be an object or array, else `UnexpectedResponse`.

Reuse the 12 s per-request timeout pattern from `UgreenClient.SendAsync` (linked `CancellationTokenSource`, `NasHttp.RequestTimeout`), and the same three `catch` blocks.

`GetStatusAsync` starts with the same loop UGREEN has:

```csharp
while (required.IsFailure && required.Error == NasApiErrors.ActionRefused && _sessions.HasUntriedCredential(endpoint))
```

Wrap the `SynologyParser.Parse` call in the same `catch (FormatException or InvalidOperationException or OverflowException)` → log a warning without values → `UnexpectedResponse`.

### 5.3 DSM auto-block (error 407): new error

DSM's **Auto Block** blocks an IP after N failed sign-ins (default 10 in 5 min, often stricter). Unlike a wrong password, 407 means **every further attempt from this PC is pointless and may extend the block**, and trying the next drive account counts too.

- Add to `NasApiErrors`:
  ```csharp
  public static readonly Error AddressBlocked = Error.Problem(
      "NasApi.AddressBlocked",
      "The NAS has blocked this computer after too many failed sign-ins. Unblock it on the NAS, then search again.");
  ```
- `Error_NasApi_AddressBlocked` in all six `.resx` files. For the user-facing text, name the place: *Control Panel → Security → Protection → Allow/Block List* (DSM 7). Keep the error itself vendor-neutral.
- In `NasSessions.SessionAsync`: `AddressBlocked` is **not** a refusal (the loop must stop, not move to the next credential), **and** the whole endpoint is benched for `RejectionLifetime` (30 min) so the 2-minute `NasHealthService` sweep does not keep knocking. `Forget(id)` clears it, so **Search again** after unblocking works at once. Add a test for each of: loop stops, sweep inside 30 min does not call login, `Forget` clears it.

### 5.4 Power

`RequestAsync(endpoint, "SYNO.Core.System", "reboot" | "shutdown", …, requireData: false)` with the version forced to **1** (both methods exist only in v1). `success == true` → `Result.Success()`. No `Suppress` handle (see design doc). If DSM drops the connection mid-reply during a shutdown, keep the `Unreachable` error rather than guessing success: the existing vendors do the same, and the watchdog shows the drives dropping anyway.

### 5.5 Logging

`logger.LogDebug("A Synology request failed: {Code}", code)` style only. Never log the URL (it contains `_sid`), the form body, the host, or any `data` content. `NasEndpoint.ToString` and `NasCredential.ToString` already redact; never interpolate their properties.

---

## 6. Tests

Use raw string literals like `UgreenParserTests`. Use RFC 5737 addresses (`192.0.2.x`) and fake serials. **Capture real DSM 7 `load_info` replies** (§8) and add them as fixtures with serials and `unique_key` scrubbed. The reference library only ships DSM 5/6 storage fixtures.

`SynologyParserTests`, at minimum:
- full happy path: utilization + dsm info + system info + storage + network → every field in §4.1–4.3
- CPU % is the sum of the three loads; memory KiB × 1024
- network picks `device == "total"`, not `eth0`
- **volume-based pools: a pool at 100 % allocated with a volume at 40 % produces one `NasPool` at 40 %** (the regression test for the §4.2 trap)
- state is the worse of volume and parent pool; `disk_failure_number > 0` → at least `Degraded`
- every row of the §4.4 tables (`[Theory]` + `[InlineData]`), plus unknown text → `Unknown`
- disk kind: NVMe, SSD, HDD, USB → External, ebox → not External
- padded model is trimmed; `size_total` as string
- `exceed_bad_sector_thr` → Warning; worst-of ordering
- missing optional readings → empty sections, no exception
- firmware: available / not available / `data` without `update`
- `Uptime` from `"123:45:12"`

`SynologyClientTests` (copy the `RoutedHandler` setup from `QnapClientTests`):
- probe accepts an Info reply and rejects a QNAP/UGREEN/HTML reply
- discovery → login (POST, password **not** in any URL) → status, with `_sid` on every request
- the `path` from Info is honoured (serve `SYNO.Core.System.Utilization` from `foo.cgi` in the test)
- version capping: Info says `maxVersion: 9`, request uses the cap
- 119 on a reading → one fresh sign-in → retry succeeds
- 105 on Utilization with two credentials → second credential used; first benched
- 403 at login → `TwoStepVerification`
- 407 at login → `AddressBlocked`, second credential **not** tried
- firmware check called once across two `GetStatusAsync` calls (6 h cache)
- `PowerAsync` sends `version=1` and `method=reboot` / `shutdown`
- no request ever hits an API whose name contains `Smart`

`NasSystemClientTests`: a Synology detection is returned when only the Synology probe accepts.

Run: `./scripts/test.ps1` (or `dotnet test Helix.slnx`). All three suites must pass on Windows; the Application suite on macOS.

---

## 7. UI, docs, changelog

- No new XAML. The NAS page and health card are vendor-neutral; only `VendorName` changes.
- `.resx`: update `NasEmptyHint` and `NasHealthNone` in all six languages, keeping each language's own grammar for the list ("QNAP, Synology of UGREEN" in Dutch, etc.). Add `Error_NasApi_AddressBlocked`.
- `docs/design/nas-monitor.md`: add `### Synology (DSM)` with: discovery via `SYNO.API.Info`, POST sign-in and `_sid`, the error table, **why volumes not pools**, why Utilization is required, the auto-block rule, no SMART, CPU temperature not available. Update the detection paragraph (ports 5001, 5000) and "Adding a vendor".
- `website/app/docs/nas-monitor/page.mdx`: supported systems list, the Port/HTTPS defaults row (`5000 (5001 with HTTPS) on Synology`), the "No NAS found" port list, and a Synology note on 2-step verification and Auto Block.
- `CHANGELOG.md` under `[Unreleased]`:
  ```
  ### Added
  - **Synology in the NAS monitor.** DSM 7 (and 6.2) systems behind your drives are found
    and shown like QNAP and UGREEN: CPU, memory, network, temperature, volumes with their
    RAID type, disks, UPS, firmware updates, restart and shut down.
  ```
- Do **not** re-record website media; the maintainer does that with `website/scripts/record-media.py`.

---

## 8. VERIFY on a real DSM before calling it done

Some of these cannot be settled from documentation. Do them against a real box (DSM 7.2 or later), or ask the maintainer for the captured replies, and write what you found into the design doc.

1. **Non-admin account:** which of Utilization / DSM.Info / Storage return 105. Adjust the required reading if needed (§3).
2. **DSM 7 `load_info`:** capture a full reply. Confirm `volumes[].status`, `storagePools[].status`, `storagePools[].desc`, `disks[].status`, `smart_status`, `diskType` values for NVMe. Extend §4.4 tables from what you see; add the reply as a test fixture.
3. **Disk sleep:** enable HDD hibernation (Control Panel → Hardware & Power → HDD Hibernation, 10 min), leave Helix's NAS page **closed** for 30 min with drives mounted but idle, then check Log Center for hibernation entries. Then repeat with the page **open** (5 s polling). If `load_info` wakes disks, make Storage a slower reading (cache it for 10 minutes in the client, like firmware, and document it). Also note any field in `load_info` that marks a sleeping disk and map `IsSleeping`.
4. **UPS:** reply shape of `SYNO.Core.ExternalDevice.UPS/get` with and without a UPS connected. Map model and charge only if they are present; otherwise leave `Ups` null.
5. **Fans:** reply of `SYNO.Core.Hardware.RemoteFanStatus/get`. Map to `NasFan(Name, Rpm: null, HasAlert)` only if it reports a fault flag. A fan stopped by a quiet mode is not a fault. If it says nothing useful, leave `Fans` empty and remove the call.
6. **Temperature:** check that `dsmInfo.temperature` on a busy box stays under the 60 °C system rule. If DSM's figure is really a CPU/board sensor that idles near 60, map it to `CpuTemperatureCelsius` instead and note why.
7. **POST sign-in** works on DSM 7.2. If DSM 7.2's `SYNO.API.Auth` requires the encrypted login (`SYNO.API.Encryption`) for this account, report it rather than sending the password in a URL.

---

## 9. Definition of done

- [ ] A Synology behind any drive appears on the NAS page within one sweep, with no user input.
- [ ] A non-admin drive account leads to **Use another account**, not a stuck error, and is not retried for 30 min.
- [ ] 2-step accounts show the existing 2-step message.
- [ ] Wrong passwords never trigger more than one sign-in per credential per 30 min; error 407 stops all sign-ins to that NAS for 30 min.
- [ ] A Synology with healthy volumes shows **Everything looks healthy** (no false "pool full").
- [ ] No request to any SMART API; disks still hibernate (§8.3).
- [ ] Restart and shut down work and are asked first.
- [ ] No code comments; namespaces match folders; all strings in six `.resx` files.
- [ ] `dotnet build Helix.slnx` and all test suites green; architecture and `ErrorResourceTests` pass.
- [ ] Design doc, CLAUDE.md line, website page and CHANGELOG updated.
- [ ] No hosts, user names, passwords or sids in any log line (grep your diff for `Log` calls).

Work on a branch (`feat/nas-synology`). Commit in steps: domain + vendor enum → parser + parser tests → client + client tests → sessions `AddressBlocked` → UI strings → docs. Open one PR.
