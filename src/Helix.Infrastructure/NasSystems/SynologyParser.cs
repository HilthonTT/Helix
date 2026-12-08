using Helix.Application.Abstractions.NasSystems;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Helix.Infrastructure.NasSystems;

internal static partial class SynologyParser
{
    public const string InfoApi = "SYNO.API.Info";
    public const string AuthApi = "SYNO.API.Auth";

    public static readonly int[] SessionExpiredCodes = [106, 107, 119];
    public static readonly int[] PrivilegeCodes = [105, 160];
    public static readonly int[] NotAvailableCodes = [102, 103, 104];
    public static readonly int[] MissingParameterCodes = [101, 103];

    private static readonly int[] RejectedSignInCodes = [400, 401, 408, 409, 410, 411];
    private static readonly int[] TwoStepCodes = [403, 404, 406];
    private const int PermissionDeniedCode = 402;
    private const int AddressBlockedCode = 407;

    public sealed record Api(string Path, int MinVersion, int MaxVersion);

    public static bool Succeeded(JsonElement reply) =>
        At(reply, "success") is { ValueKind: JsonValueKind.True };

    public static int? ErrorCode(JsonElement reply) => NasValues.Int(Text(At(reply, "error", "code")));

    public static Error SignInError(int? code) => code switch
    {
        int c when RejectedSignInCodes.Contains(c) => NasApiErrors.SignInRejected,
        int c when TwoStepCodes.Contains(c) => NasApiErrors.TwoStepVerification,
        PermissionDeniedCode => NasApiErrors.ActionRefused,
        AddressBlockedCode => NasApiErrors.AddressBlocked,
        int c when PrivilegeCodes.Contains(c) => NasApiErrors.ActionRefused,
        _ => NasApiErrors.UnexpectedResponse,
    };

    public static Error RequestError(int? code) => code switch
    {
        int c when PrivilegeCodes.Contains(c) => NasApiErrors.ActionRefused,
        int c when NotAvailableCodes.Contains(c) => NasApiErrors.NotSupported,
        _ => NasApiErrors.UnexpectedResponse,
    };

    public static bool IsSessionExpired(int? code) => code is int c && SessionExpiredCodes.Contains(c);

    public static bool IsMissingParameter(int? code) => code is int c && MissingParameterCodes.Contains(c);

    public static bool IsInfoReply(string body)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(body);
            JsonElement root = document.RootElement;

            return root.ValueKind == JsonValueKind.Object &&
                   Succeeded(root) &&
                   At(root, "data", AuthApi) is { ValueKind: JsonValueKind.Object };
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static Dictionary<string, Api> Apis(JsonElement data)
    {
        Dictionary<string, Api> apis = new(StringComparer.Ordinal);

        if (data.ValueKind != JsonValueKind.Object)
        {
            return apis;
        }

        foreach (JsonProperty property in data.EnumerateObject())
        {
            if (Text(At(property.Value, "path")) is not string path)
            {
                continue;
            }

            int min = NasValues.Int(Text(At(property.Value, "minVersion"))) ?? 1;
            int max = NasValues.Int(Text(At(property.Value, "maxVersion"))) ?? min;

            apis[property.Name] = new Api(path, min, max);
        }

        return apis;
    }

    public static int? Version(Api api, int cap, bool exact = false)
    {
        if (exact)
        {
            return cap >= api.MinVersion && cap <= api.MaxVersion ? cap : null;
        }

        int version = Math.Min(api.MaxVersion, cap);

        return version >= api.MinVersion ? version : null;
    }

    public static NasSystemStatus Parse(
        JsonElement utilization,
        JsonElement? dsmInfo,
        JsonElement? systemInfo,
        JsonElement? storage,
        JsonElement? network,
        JsonElement? ups,
        NasFirmware? firmware)
    {
        string? osVersion = Text(At(dsmInfo, "version_string")) ?? Text(At(systemInfo, "firmware_ver"));

        long? totalKib = NasValues.Whole(Text(At(utilization, "memory", "total_real")));
        long? availableKib = NasValues.Whole(Text(At(utilization, "memory", "avail_real")));

        JsonElement? total = NetworkTotal(utilization);

        return new NasSystemStatus
        {
            Model = Text(At(dsmInfo, "model")) ?? Text(At(systemInfo, "model")),
            Serial = Text(At(dsmInfo, "serial")) ?? Text(At(systemInfo, "serial")),
            OsVersion = osVersion,
            DeviceName = Text(At(network, "hostname")),
            CpuModel = CpuModel(systemInfo),
            Uptime = Uptime(dsmInfo, systemInfo),
            CpuPercent = CpuPercent(utilization),
            CpuTemperatureCelsius = null,
            SystemTemperatureCelsius = NasValues.Positive(NasValues.Number(Text(At(dsmInfo, "temperature")))) ??
                                       NasValues.Positive(NasValues.Number(Text(At(systemInfo, "sys_temp")))),
            MemoryPercent = NasValues.Number(Text(At(utilization, "memory", "real_usage"))),
            MemoryTotalBytes = totalKib * 1024,
            MemoryUsedBytes = totalKib is long t && availableKib is long a ? Math.Max(0, t - a) * 1024 : null,
            DownloadBytesPerSecond = NasValues.Number(Text(At(total, "rx"))),
            UploadBytesPerSecond = NasValues.Number(Text(At(total, "tx"))),
            Pools = Pools(storage),
            Disks = Disks(storage),
            Fans = [],
            Ups = Ups(ups),
            Firmware = firmware is null
                ? osVersion is null ? null : new NasFirmware(osVersion, null)
                : firmware with { InstalledVersion = firmware.InstalledVersion ?? osVersion },
        };
    }

    public static NasFirmware Firmware(JsonElement data)
    {
        JsonElement update = At(data, "update") is { ValueKind: JsonValueKind.Object } nested ? nested : data;

        bool available = At(update, "available") is JsonElement flag && Truthy(flag) == true;

        return new NasFirmware(null, available ? Text(At(update, "version")) : null);
    }

    internal static TimeSpan? ParseUptime(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        string[] parts = raw.Trim().Split(':');
        if (parts.Length is < 2 or > 3)
        {
            return NasValues.Number(raw) is double seconds and >= 0 ? TimeSpan.FromSeconds(seconds) : null;
        }

        long total = 0;

        foreach (string part in parts)
        {
            if (!long.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out long value))
            {
                return null;
            }

            total = checked(total * 60 + value);
        }

        if (parts.Length == 2)
        {
            total *= 60;
        }

        return TimeSpan.FromSeconds(total);
    }

    internal static NasPoolState PoolState(string? status)
    {
        string text = status?.Trim().ToLowerInvariant() ?? string.Empty;

        if (text.Length == 0)
        {
            return NasPoolState.Unknown;
        }

        if (text.Contains("crash"))
        {
            return NasPoolState.Corrupted;
        }

        if (text.Contains("degrad"))
        {
            return NasPoolState.Degraded;
        }

        if (ContainsAny(text, "repair", "rebuild", "resync"))
        {
            return NasPoolState.Rebuilding;
        }

        if (ContainsAny(text, "attention", "warn", "read_only", "readonly"))
        {
            return NasPoolState.Warning;
        }

        if (ContainsAny(text, "expand", "migrat", "scrub", "parity", "background", "creating", "deploy", "convert"))
        {
            return NasPoolState.Busy;
        }

        return text.Contains("normal") ? NasPoolState.Normal : NasPoolState.Unknown;
    }

    internal static NasDiskState DiskState(string? status)
    {
        string text = status?.Trim().ToLowerInvariant() ?? string.Empty;

        if (text.Length == 0)
        {
            return NasDiskState.Unknown;
        }

        if (ContainsAny(text, "crash", "fail", "system_partition_failed"))
        {
            return NasDiskState.Failure;
        }

        if (ContainsAny(text, "warn", "attention"))
        {
            return NasDiskState.Warning;
        }

        if (text.Contains("locked"))
        {
            return NasDiskState.Locked;
        }

        return ContainsAny(text, "normal", "initialized", "not_use", "not_init")
            ? NasDiskState.Normal
            : NasDiskState.Unknown;
    }

    internal static NasDiskState? SmartState(string? status)
    {
        string text = status?.Trim().ToLowerInvariant() ?? string.Empty;

        if (text.Length == 0)
        {
            return null;
        }

        if (ContainsAny(text, "abnormal", "failing", "damage"))
        {
            return NasDiskState.Critical;
        }

        if (ContainsAny(text, "attention", "warning"))
        {
            return NasDiskState.Warning;
        }

        return ContainsAny(text, "normal", "safe") ? NasDiskState.Normal : null;
    }

    internal static NasDiskState Worse(NasDiskState a, NasDiskState b) => Rank(b) > Rank(a) ? b : a;

    internal static NasPoolState Worse(NasPoolState a, NasPoolState b) => b > a ? b : a;

    internal static string? Level(string? deviceType)
    {
        string? text = NasValues.Text(deviceType);
        if (text is null)
        {
            return null;
        }

        string key = text.ToLowerInvariant();

        return key switch
        {
            "shr_with_2_disk_protect" => "SHR-2",
            "shr_with_1_disk_protect" or "shr" => "SHR",
            "shr_without_disk_protect" => "SHR (no protection)",
            "basic" => "Basic",
            "jbod" => "JBOD",
            _ when key.StartsWith("raid_", StringComparison.Ordinal) => "RAID " + text[5..].ToUpperInvariant(),
            _ => text,
        };
    }

    internal static NasDiskKind DiskKind(JsonElement disk)
    {
        string diskType = Text(At(disk, "diskType")) ?? string.Empty;
        string id = Text(At(disk, "id")) ?? string.Empty;

        if (diskType.Contains("NVMe", StringComparison.OrdinalIgnoreCase) ||
            diskType.Contains("M.2", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("nvme", StringComparison.OrdinalIgnoreCase))
        {
            return NasDiskKind.M2;
        }

        string container = Text(At(disk, "container", "type")) ?? string.Empty;

        if (container.Equals("usb", StringComparison.OrdinalIgnoreCase) ||
            container.Equals("esata", StringComparison.OrdinalIgnoreCase))
        {
            return NasDiskKind.External;
        }

        return At(disk, "isSsd") is JsonElement ssd && Truthy(ssd) == true ? NasDiskKind.Ssd : NasDiskKind.Hdd;
    }

    private static int Rank(NasDiskState state) => state switch
    {
        NasDiskState.Failure => 5,
        NasDiskState.Critical => 4,
        NasDiskState.Warning => 3,
        NasDiskState.Locked => 2,
        NasDiskState.Normal => 1,
        _ => 0,
    };

    private static double? CpuPercent(JsonElement utilization)
    {
        double? user = NasValues.Number(Text(At(utilization, "cpu", "user_load")));
        double? system = NasValues.Number(Text(At(utilization, "cpu", "system_load")));
        double? other = NasValues.Number(Text(At(utilization, "cpu", "other_load")));

        if (user is null && system is null && other is null)
        {
            return null;
        }

        return Math.Clamp((user ?? 0) + (system ?? 0) + (other ?? 0), 0, 100);
    }

    private static JsonElement? NetworkTotal(JsonElement utilization)
    {
        if (At(utilization, "network") is not { ValueKind: JsonValueKind.Array } list)
        {
            return null;
        }

        foreach (JsonElement entry in list.EnumerateArray())
        {
            if (string.Equals(Text(At(entry, "device")), "total", StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        return null;
    }

    private static string? CpuModel(JsonElement? systemInfo)
    {
        string[] parts = new[] { "cpu_vendor", "cpu_family", "cpu_series" }
            .Select(name => Text(At(systemInfo, name)))
            .OfType<string>()
            .ToArray();

        return parts.Length == 0 ? null : string.Join(' ', parts);
    }

    private static TimeSpan? Uptime(JsonElement? dsmInfo, JsonElement? systemInfo)
    {
        if (NasValues.Number(Text(At(dsmInfo, "uptime"))) is double seconds and >= 0)
        {
            return TimeSpan.FromSeconds(seconds);
        }

        return ParseUptime(Text(At(systemInfo, "up_time")));
    }

    private static List<NasPool> Pools(JsonElement? storage)
    {
        if (At(storage, "volumes") is not { ValueKind: JsonValueKind.Array } volumes)
        {
            return [];
        }

        JsonElement[] pools = At(storage, "storagePools") is { ValueKind: JsonValueKind.Array } list
            ? [.. list.EnumerateArray()]
            : [];

        List<NasPool> result = [];

        foreach (JsonElement volume in volumes.EnumerateArray())
        {
            JsonElement? parent = ParentPool(volume, pools);

            NasPoolState state = Worse(
                VolumeState(volume),
                parent is JsonElement pool ? VolumeState(pool) : NasPoolState.Unknown);

            result.Add(new NasPool(
                VolumeName(volume, result.Count),
                Text(At(parent, "desc")) ??
                    Level(Text(At(parent, "device_type"))) ??
                    Level(Text(At(volume, "device_type"))),
                state,
                NasValues.Whole(Text(At(volume, "size", "total"))) ?? 0,
                NasValues.Whole(Text(At(volume, "size", "used"))) ?? 0,
                At(parent, "disks") is { ValueKind: JsonValueKind.Array } disks ? disks.GetArrayLength() : null));
        }

        return result;
    }

    private static NasPoolState VolumeState(JsonElement element)
    {
        NasPoolState state = PoolState(Text(At(element, "status")));

        if (NasValues.Int(Text(At(element, "disk_failure_number"))) is > 0 &&
            state is NasPoolState.Normal or NasPoolState.Busy)
        {
            return NasPoolState.Degraded;
        }

        return state;
    }

    private static JsonElement? ParentPool(JsonElement volume, JsonElement[] pools)
    {
        string? poolPath = Text(At(volume, "pool_path"));
        string? id = Text(At(volume, "id"));

        foreach (JsonElement pool in pools)
        {
            if (poolPath is not null && Text(At(pool, "id")) == poolPath)
            {
                return pool;
            }

            if (id is not null && Text(At(pool, "deploy_path")) == id)
            {
                return pool;
            }

            if (id is not null &&
                At(pool, "pool_child") is { ValueKind: JsonValueKind.Array } children &&
                children.EnumerateArray().Any(child => Text(At(child, "id")) == id))
            {
                return pool;
            }
        }

        return null;
    }

    private static string VolumeName(JsonElement volume, int index)
    {
        if (Text(At(volume, "vol_path")) is string path)
        {
            Match match = VolumePathRegex().Match(path);
            if (match.Success)
            {
                return $"Volume {match.Groups[1].Value}";
            }
        }

        if (Text(At(volume, "num_id")) is string number)
        {
            return $"Volume {number}";
        }

        return Text(At(volume, "id")) ?? $"Volume {index + 1}";
    }

    private static List<NasDisk> Disks(JsonElement? storage)
    {
        if (At(storage, "disks") is not { ValueKind: JsonValueKind.Array } disks)
        {
            return [];
        }

        List<NasDisk> result = [];

        foreach (JsonElement disk in disks.EnumerateArray())
        {
            NasDiskState state = DiskState(Text(At(disk, "status")));

            if (SmartState(Text(At(disk, "smart_status"))) is NasDiskState smart)
            {
                state = Worse(state, smart);
            }

            if (At(disk, "exceed_bad_sector_thr") is JsonElement bad && Truthy(bad) == true ||
                At(disk, "below_remain_life_thr") is JsonElement life && Truthy(life) == true)
            {
                state = Worse(state, NasDiskState.Warning);
            }

            result.Add(new NasDisk(
                Text(At(disk, "name")) ?? Text(At(disk, "id")) ?? (result.Count + 1).ToString(CultureInfo.InvariantCulture),
                Text(At(disk, "model")),
                Text(At(disk, "serial")),
                DiskKind(disk),
                NasValues.Whole(Text(At(disk, "size_total"))),
                state,
                NasValues.Positive(NasValues.Number(Text(At(disk, "temp")))),
                null,
                null));
        }

        return result;
    }

    private static NasUps? Ups(JsonElement? ups)
    {
        if (ups is not { ValueKind: JsonValueKind.Object } data)
        {
            return null;
        }

        if (At(data, "usb_ups_connect") is JsonElement connected && Truthy(connected) == false)
        {
            return null;
        }

        string? model = Text(At(data, "model"));
        int? charge = NasValues.Int(Text(At(data, "charge"))) ?? NasValues.Int(Text(At(data, "battery_charge")));

        return model is null && charge is null ? null : new NasUps(model, charge);
    }

    private static bool ContainsAny(string text, params string[] keywords) =>
        keywords.Any(keyword => text.Contains(keyword, StringComparison.Ordinal));

    private static bool? Truthy(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Number => value.GetDouble() != 0,
        JsonValueKind.String => value.GetString()?.Trim().ToUpperInvariant() switch
        {
            "1" or "TRUE" or "YES" => true,
            "0" or "FALSE" or "NO" => false,
            _ => null,
        },
        _ => null,
    };

    internal static JsonElement? At(JsonElement? element, params object[] path) => UgreenParser.At(element, path);

    internal static string? Text(JsonElement? element) => UgreenParser.Text(element);

    [GeneratedRegex(@"^/volume(\w+)$", RegexOptions.IgnoreCase)]
    private static partial Regex VolumePathRegex();
}
