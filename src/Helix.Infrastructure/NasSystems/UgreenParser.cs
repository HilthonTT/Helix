using Helix.Application.Abstractions.NasSystems;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Helix.Infrastructure.NasSystems;

internal static partial class UgreenParser
{
    public const int SessionExpiredCode = 1024;

    public static NasSystemStatus Parse(
        JsonElement machine,
        JsonElement? systemStatus,
        JsonElement? stats,
        JsonElement? network,
        JsonElement? pools,
        JsonElement? disks,
        JsonElement? temperatures,
        NasFirmware? firmware)
    {
        JsonElement? cpu = At(stats, "overview", "cpu", 0);

        return new NasSystemStatus
        {
            Model = Text(At(machine, "common", "model")),
            Serial = Text(At(machine, "common", "serial")),
            OsVersion = Text(At(machine, "common", "system_version")),
            CpuModel = Text(At(machine, "hardware", "cpu", 0, "model")),
            DeviceName = Text(At(systemStatus, "dev_name")),
            Uptime = NasValues.Number(Text(At(systemStatus, "total_run_time"))) is double seconds and >= 0
                ? TimeSpan.FromSeconds(seconds)
                : null,
            CpuPercent = NasValues.Number(Text(At(cpu, "used_percent"))),
            CpuTemperatureCelsius = NasValues.Positive(NasValues.Number(Text(At(cpu, "temp")))),
            MemoryPercent = NasValues.Number(Text(At(stats, "overview", "mem", 0, "used_percent"))),
            MemoryTotalBytes = NasValues.Whole(Text(At(stats, "mem", "structure", "total"))),
            MemoryUsedBytes = NasValues.Whole(Text(At(stats, "mem", "structure", "used"))),
            UploadBytesPerSecond = NasValues.Number(Text(At(network, "series", 0, "send_rate"))),
            DownloadBytesPerSecond = NasValues.Number(Text(At(network, "series", 0, "recv_rate"))),
            Fans = Fans(stats),
            Pools = Pools(pools),
            Disks = Disks(disks, stats, temperatures),
            Ups = Ups(machine),
            Firmware = firmware ?? (Text(At(machine, "common", "system_version")) is string installed ? new NasFirmware(installed, null) : null),
        };
    }

    public static NasFirmware? Firmware(JsonElement data)
    {
        if (At(data, "request_failed_reason") is JsonElement failed &&
            failed.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined) &&
            NasValues.Number(Text(failed)) is not 0)
        {
            return null;
        }

        return new NasFirmware(Text(At(data, "current_version")), Text(At(data, "remote_base", "versionName")));
    }

    internal static NasPoolState PoolState(int? code) => code switch
    {
        0 => NasPoolState.Normal,
        1 or 14 => NasPoolState.Rebuilding,
        2 => NasPoolState.Warning,
        3 => NasPoolState.Degraded,
        4 => NasPoolState.Corrupted,
        5 or 6 or 7 or 8 or 11 or 12 or 13 => NasPoolState.Busy,
        9 or 10 => NasPoolState.Rebuilding,
        _ => NasPoolState.Unknown,
    };

    internal static NasDiskState DiskState(int? code) => code switch
    {
        1 => NasDiskState.Normal,
        2 => NasDiskState.Warning,
        3 => NasDiskState.Critical,
        4 => NasDiskState.Failure,
        5 => NasDiskState.Locked,
        _ => NasDiskState.Unknown,
    };

    internal static NasDiskKind DiskKind(int? code) => code switch
    {
        0 => NasDiskKind.Hdd,
        1 => NasDiskKind.Ssd,
        2 => NasDiskKind.M2,
        3 or 4 or 5 => NasDiskKind.External,
        _ => NasDiskKind.Unknown,
    };

    internal static string Slot(string? raw, int index)
    {
        string text = raw?.Trim() ?? string.Empty;

        Match sata = SataRegex().Match(text);
        if (sata.Success)
        {
            return sata.Groups[1].Value;
        }

        Match nvme = NvmeRegex().Match(text);
        if (nvme.Success)
        {
            return $"M.2-{nvme.Groups[1].Value}";
        }

        return text.Length > 0 ? text : (index + 1).ToString(CultureInfo.InvariantCulture);
    }

    private static List<NasFan> Fans(JsonElement? stats)
    {
        List<NasFan> fans = [];

        AddFans(fans, At(stats, "overview", "cpu_fan"), "CPU");
        AddFans(fans, At(stats, "overview", "device_fan"), null);

        return fans;
    }

    private static void AddFans(List<NasFan> fans, JsonElement? list, string? prefix)
    {
        if (list is not { ValueKind: JsonValueKind.Array } array)
        {
            return;
        }

        int index = 0;

        foreach (JsonElement fan in array.EnumerateArray())
        {
            index++;

            string name = prefix is null
                ? index.ToString(CultureInfo.InvariantCulture)
                : array.GetArrayLength() == 1 ? prefix : $"{prefix} {index}";

            fans.Add(new NasFan(name, NasValues.Int(Text(At(fan, "speed"))), false));
        }
    }

    private static List<NasPool> Pools(JsonElement? pools)
    {
        if (At(pools, "result") is not { ValueKind: JsonValueKind.Array } result)
        {
            return [];
        }

        List<NasPool> list = [];

        foreach (JsonElement pool in result.EnumerateArray())
        {
            string name = Text(At(pool, "label")) ?? Text(At(pool, "name")) ?? $"Pool {list.Count + 1}";

            long total = NasValues.Whole(Text(At(pool, "total"))) ?? 0;
            long? used = NasValues.Whole(Text(At(pool, "used")));
            long? free = NasValues.Whole(Text(At(pool, "free")));

            list.Add(new NasPool(
                name,
                Text(At(pool, "level")),
                PoolState(NasValues.Int(Text(At(pool, "status")))),
                total,
                used ?? (free is long f ? Math.Max(0, total - f) : 0),
                NasValues.Int(Text(At(pool, "total_disk_num")))));
        }

        return list;
    }

    private static List<NasDisk> Disks(JsonElement? disks, JsonElement? stats, JsonElement? temperatures)
    {
        if (At(disks, "result") is not { ValueKind: JsonValueKind.Array } result)
        {
            return [];
        }

        List<NasDisk> list = [];
        int index = 0;

        foreach (JsonElement disk in result.EnumerateArray())
        {
            string? model = Text(At(disk, "model"));
            string? brand = Text(At(disk, "brand")) ?? Text(At(disk, "manufacturer"));

            JsonElement? sleep = At(temperatures, "disk_list", index, "is_sleep");

            list.Add(new NasDisk(
                Slot(Text(At(disk, "slot")) ?? Text(At(disk, "dev_name")), index),
                brand is not null && model is not null && !model.StartsWith(brand, StringComparison.OrdinalIgnoreCase)
                    ? $"{brand} {model}"
                    : model ?? brand,
                Text(At(disk, "serial")),
                DiskKind(NasValues.Int(Text(At(disk, "type")))),
                NasValues.Whole(Text(At(disk, "size"))),
                DiskState(NasValues.Int(Text(At(disk, "status")))),
                NasValues.Positive(NasValues.Number(Text(At(stats, "disk", "series", index + 1, "temperature")))),
                NasValues.Whole(Text(At(disk, "power_on_hours"))),
                sleep is JsonElement value ? Truthy(value) : null));

            index++;
        }

        return list;
    }

    private static NasUps? Ups(JsonElement machine)
    {
        if (At(machine, "hardware", "ups", 0) is not JsonElement ups || ups.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return new NasUps(Text(At(ups, "model")), NasValues.Int(Text(At(ups, "power_free"))));
    }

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

    internal static JsonElement? At(JsonElement? element, params object[] path)
    {
        if (element is not JsonElement current)
        {
            return null;
        }

        foreach (object step in path)
        {
            switch (step)
            {
                case string name when current.ValueKind == JsonValueKind.Object && current.TryGetProperty(name, out JsonElement child):
                    current = child;
                    break;
                case int index when current.ValueKind == JsonValueKind.Array && index >= 0 && index < current.GetArrayLength():
                    current = current[index];
                    break;
                default:
                    return null;
            }
        }

        return current;
    }

    internal static string? Text(JsonElement? element) => element switch
    {
        { ValueKind: JsonValueKind.String } value => NasValues.Text(value.GetString()),
        { ValueKind: JsonValueKind.Number } value => value.GetRawText(),
        { ValueKind: JsonValueKind.True } => "1",
        { ValueKind: JsonValueKind.False } => "0",
        _ => null,
    };

    [GeneratedRegex(@"^s?ata(\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex SataRegex();

    [GeneratedRegex(@"^nvme(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex NvmeRegex();
}
