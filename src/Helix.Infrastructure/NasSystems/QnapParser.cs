using Helix.Application.Abstractions.NasSystems;
using System.Xml;
using System.Xml.Linq;

namespace Helix.Infrastructure.NasSystems;

internal static class QnapParser
{
    private const double BandwidthSampleSeconds = 5;

    private const long BytesPerMebibyte = 1024L * 1024;

    private static readonly XmlReaderSettings ReaderSettings = new()
    {
        DtdProcessing = DtdProcessing.Ignore,
        XmlResolver = null,
        IgnoreWhitespace = true,
    };

    public static XElement Load(string xml)
    {
        using var text = new StringReader(xml);
        using XmlReader reader = XmlReader.Create(text, ReaderSettings);

        XDocument document = XDocument.Load(reader);

        return document.Root is { Name.LocalName: "QDocRoot" } root
            ? root
            : throw new FormatException("The response has no QDocRoot.");
    }

    public static bool IsSessionExpired(XElement root) => Value(root, "authPassed") == "0";

    public static string? SessionId(XElement root) => NasValues.Text(Value(root, "authSid"));

    public static bool NeedsTwoStepVerification(XElement root) =>
        Value(root, "need_2sv") == "1" || Value(root, "need2sv") == "1";

    public static NasSystemStatus Parse(
        XElement sysinfo,
        XElement? smart,
        XElement? volumes,
        XElement? bandwidth,
        NasFirmware? firmware)
    {
        XElement? info = Child(sysinfo, "func", "ownContent", "root");

        double? totalMemory = NasValues.Number(Value(info, "total_memory"));
        double? freeMemory = NasValues.Number(Value(info, "free_memory"));

        long? memoryTotal = totalMemory is double total ? (long)(total * BytesPerMebibyte) : null;
        long? memoryUsed = totalMemory is double t && freeMemory is double f ? (long)((t - f) * BytesPerMebibyte) : null;

        (double? upload, double? download) = Bandwidth(bandwidth);

        return new NasSystemStatus
        {
            Model = NasValues.Text(Value(sysinfo, "model", "displayModelName")) ?? NasValues.Text(Value(sysinfo, "model", "modelName")),
            Serial = NasValues.Text(Value(info, "serial_number")),
            DeviceName = NasValues.Text(Value(info, "server_name")),
            OsVersion = InstalledVersion(sysinfo),
            CpuModel = NasValues.Text(Value(info, "cpu_model")),
            Uptime = Uptime(info),
            CpuPercent = NasValues.Number(Value(info, "cpu_usage")),
            CpuTemperatureCelsius = NasValues.Positive(NasValues.Number(Value(info, "cpu_tempc"))),
            SystemTemperatureCelsius = NasValues.Positive(NasValues.Number(Value(info, "sys_tempc"))),
            MemoryTotalBytes = memoryTotal,
            MemoryUsedBytes = memoryUsed,
            UploadBytesPerSecond = upload,
            DownloadBytesPerSecond = download,
            Fans = Fans(info),
            Disks = Disks(smart),
            Pools = Volumes(volumes),
            Firmware = firmware ?? (InstalledVersion(sysinfo) is string installed ? new NasFirmware(installed, null) : null),
        };
    }

    public static string? InstalledVersion(XElement sysinfo)
    {
        string? version = NasValues.Text(Value(sysinfo, "firmware", "version"));
        string? build = NasValues.Text(Value(sysinfo, "firmware", "build"));

        return version is null ? null : build is null ? version : $"{version} ({build})";
    }

    public static string? AvailableVersion(XElement firmUpdate) =>
        NasValues.Text(Value(firmUpdate, "func", "ownContent", "newVersion"));

    private static TimeSpan? Uptime(XElement? info)
    {
        int? days = NasValues.Int(Value(info, "uptime_day"));
        int? hours = NasValues.Int(Value(info, "uptime_hour"));
        int? minutes = NasValues.Int(Value(info, "uptime_min"));
        int? seconds = NasValues.Int(Value(info, "uptime_sec"));

        if (days is null && hours is null && minutes is null && seconds is null)
        {
            return null;
        }

        return new TimeSpan(days ?? 0, hours ?? 0, minutes ?? 0, seconds ?? 0);
    }

    private static List<NasFan> Fans(XElement? info)
    {
        int count = NasValues.Int(Value(info, "sysfan_count")) ?? 0;
        List<NasFan> fans = [];

        for (int i = 1; i <= count; i++)
        {
            string? speed = Value(info, $"sysfan{i}");
            if (speed is null)
            {
                continue;
            }

            int? rpm = NasValues.Int(speed);

            fans.Add(new NasFan(
                i.ToString(System.Globalization.CultureInfo.InvariantCulture),
                rpm is >= 0 ? rpm : null,
                Value(info, $"sysfan{i}_stat") == "-1"));
        }

        return fans;
    }

    private static List<NasDisk> Disks(XElement? smart)
    {
        if (Child(smart, "Disk_Info") is not XElement diskInfo)
        {
            return [];
        }

        List<NasDisk> disks = [];

        foreach (XElement entry in diskInfo.Elements("entry"))
        {
            string? model = NasValues.Text(Value(entry, "Model"));
            if (model is null)
            {
                continue;
            }

            string slot = NasValues.Text(Value(entry, "HDNo")) ?? (disks.Count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            string? ssd = NasValues.Text(Value(entry, "hd_is_ssd"));

            disks.Add(new NasDisk(
                slot,
                model,
                NasValues.Text(Value(entry, "Serial")),
                ssd is not null and not "0" ? NasDiskKind.Ssd : NasDiskKind.Hdd,
                NasValues.Size(Value(entry, "Capacity")),
                DiskState(Value(entry, "Health")),
                NasValues.Positive(NasValues.Number(Value(entry, "Temperature", "oC"))),
                null,
                null));
        }

        return disks;
    }

    internal static NasDiskState DiskState(string? health)
    {
        string text = health?.Trim().ToUpperInvariant() ?? string.Empty;

        return text switch
        {
            "" or "--" => NasDiskState.Unknown,
            "OK" or "GOOD" or "NORMAL" => NasDiskState.Normal,
            _ when text.Contains("WARN", StringComparison.Ordinal) => NasDiskState.Warning,
            _ when text.Contains("ABNORMAL", StringComparison.Ordinal) ||
                   text.Contains("ERROR", StringComparison.Ordinal) ||
                   text.Contains("BAD", StringComparison.Ordinal) ||
                   text.Contains("FAIL", StringComparison.Ordinal) => NasDiskState.Failure,
            _ => NasDiskState.Unknown,
        };
    }

    internal static NasPoolState VolumeState(string? status)
    {
        string text = status?.Trim().ToUpperInvariant() ?? string.Empty;

        return text switch
        {
            "" => NasPoolState.Unknown,
            _ when text.Contains("DEGRAD", StringComparison.Ordinal) => NasPoolState.Degraded,
            _ when text.Contains("REBUILD", StringComparison.Ordinal) || text.Contains("SYNC", StringComparison.Ordinal) => NasPoolState.Rebuilding,
            _ when text.Contains("ERROR", StringComparison.Ordinal) ||
                   text.Contains("FAIL", StringComparison.Ordinal) ||
                   text.Contains("CRASH", StringComparison.Ordinal) => NasPoolState.Corrupted,
            _ when text.Contains("WARN", StringComparison.Ordinal) => NasPoolState.Warning,
            "READY" or "NORMAL" or "GOOD" or "OK" => NasPoolState.Normal,
            _ => NasPoolState.Unknown,
        };
    }

    private static List<NasPool> Volumes(XElement? volumes)
    {
        if (volumes is null)
        {
            return [];
        }

        Dictionary<string, XElement> declared = [];

        foreach (XElement volume in Child(volumes, "volumeList")?.Elements("volume") ?? [])
        {
            if (NasValues.Text(Value(volume, "volumeValue")) is string id)
            {
                declared[id] = volume;
            }
        }

        List<NasPool> pools = [];

        foreach (XElement use in Child(volumes, "volumeUseList")?.Elements("volumeUse") ?? [])
        {
            string? id = NasValues.Text(Value(use, "volumeValue"));
            if (id is null || !declared.TryGetValue(id, out XElement? volume))
            {
                continue;
            }

            long total = NasValues.Whole(Value(use, "total_size")) ?? 0;
            long free = NasValues.Whole(Value(use, "free_size")) ?? 0;

            pools.Add(new NasPool(
                NasValues.Text(Value(volume, "volumeLabel")) ?? $"Volume {id}",
                null,
                VolumeState(Value(volume, "volumeStat") ?? Value(volume, "volumeStatus")),
                total,
                Math.Max(0, total - free),
                null));
        }

        return pools;
    }

    private static (double? Upload, double? Download) Bandwidth(XElement? bandwidth)
    {
        if (Child(bandwidth, "bandwidth_info") is not XElement info)
        {
            return (null, null);
        }

        List<XElement> interfaces = [.. info.Elements("item")];

        if (interfaces.Count == 0)
        {
            foreach ((string list, string prefix) in new[] { ("eth_index_list", "eth"), ("wlan_index_list", "wlan") })
            {
                foreach (string index in (Value(info, list) ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (info.Element(prefix + index) is XElement entry)
                    {
                        interfaces.Add(entry);
                    }
                }
            }
        }

        if (interfaces.Count == 0)
        {
            return (null, null);
        }

        double tx = interfaces.Sum(entry => NasValues.Number(Value(entry, "tx")) ?? 0);
        double rx = interfaces.Sum(entry => NasValues.Number(Value(entry, "rx")) ?? 0);

        return (tx / BandwidthSampleSeconds, rx / BandwidthSampleSeconds);
    }

    private static XElement? Child(XElement? element, params string[] path)
    {
        XElement? current = element;

        foreach (string name in path)
        {
            current = current?.Element(name);
        }

        return current;
    }

    private static string? Value(XElement? element, params string[] path) => Child(element, path)?.Value;
}
