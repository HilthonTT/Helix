using FluentAssertions;
using Helix.Application.Abstractions.NasSystems;
using Helix.Infrastructure.NasSystems;
using System.Text.Json;

namespace Infrastructure.UnitTests.NasSystems;

public class SynologyParserTests
{
    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    internal const string UtilizationData = """
        {
          "cpu": { "device": "System", "user_load": 4, "system_load": 2, "other_load": 3 },
          "memory": { "device": "Memory", "real_usage": 24, "total_real": 3867268, "avail_real": 156188 },
          "network": [ { "device": "eth0", "rx": 1, "tx": 2 }, { "device": "total", "rx": 109549, "tx": 45097 } ]
        }
        """;

    internal const string DsmInfoData = """
        { "model": "DS920+", "serial": "TEST0000001", "version_string": "DSM 7.2.2-72806 Update 3", "uptime": 90061, "temperature": 41 }
        """;

    internal const string SystemInfoData = """
        {
          "model": "DS920+", "serial": "TEST0000001", "firmware_ver": "DSM 7.2.2-72806",
          "cpu_vendor": "INTEL", "cpu_family": "Celeron", "cpu_series": "J4125",
          "sys_temp": 45, "up_time": "123:45:12"
        }
        """;

    internal const string StorageData = """
        {
          "storagePools": [
            { "id": "reuse_1", "desc": "SHR-2", "device_type": "shr_with_2_disk_protect", "status": "normal",
              "size": { "total": "1000", "used": "1000" }, "disks": [ "sata1", "sata2", "sata3", "sata4" ] }
          ],
          "volumes": [
            { "id": "volume_1", "vol_path": "/volume1", "num_id": 1, "pool_path": "reuse_1", "status": "normal",
              "size": { "total": "1000", "used": "400" } }
          ],
          "disks": [
            { "id": "sata1", "name": "Drive 1", "model": "WD40EFRX-68N32N0        ", "serial": "WD-TEST1",
              "size_total": "4000787030016", "temp": 33, "status": "normal", "smart_status": "normal",
              "isSsd": false, "diskType": "SATA", "container": { "type": "internal" } },
            { "id": "nvme0n1", "name": "M.2 Drive 1", "model": "SNV3410-400G", "serial": "NV-TEST1",
              "size_total": "400088457216", "temp": 48, "status": "normal", "smart_status": "safe",
              "isSsd": true, "diskType": "M.2 NVMe SSD", "container": { "type": "internal" } }
          ]
        }
        """;

    private static NasSystemStatus Full() => SynologyParser.Parse(
        Json(UtilizationData),
        Json(DsmInfoData),
        Json(SystemInfoData),
        Json(StorageData),
        Json("""{ "hostname": "vault" }"""),
        null,
        null);

    [Fact]
    public void Parse_Should_ReadTheSystemFigures()
    {
        NasSystemStatus status = Full();

        status.Model.Should().Be("DS920+");
        status.Serial.Should().Be("TEST0000001");
        status.OsVersion.Should().Be("DSM 7.2.2-72806 Update 3");
        status.DeviceName.Should().Be("vault");
        status.CpuModel.Should().Be("INTEL Celeron J4125");
        status.Uptime.Should().Be(TimeSpan.FromSeconds(90061));
        status.CpuPercent.Should().Be(9);
        status.CpuTemperatureCelsius.Should().BeNull();
        status.SystemTemperatureCelsius.Should().Be(41);
        status.MemoryPercent.Should().Be(24);
        status.MemoryTotalBytes.Should().Be(3867268L * 1024);
        status.MemoryUsedBytes.Should().Be((3867268L - 156188) * 1024);
        status.DownloadBytesPerSecond.Should().Be(109549);
        status.UploadBytesPerSecond.Should().Be(45097);
        status.Fans.Should().BeEmpty();
        status.Ups.Should().BeNull();
        status.Firmware.Should().Be(new NasFirmware("DSM 7.2.2-72806 Update 3", null));
    }

    [Fact]
    public void Parse_Should_ReadTheDisks()
    {
        IReadOnlyList<NasDisk> disks = Full().Disks;

        disks.Should().HaveCount(2);
        disks[0].Should().Be(new NasDisk("Drive 1", "WD40EFRX-68N32N0", "WD-TEST1", NasDiskKind.Hdd, 4000787030016, NasDiskState.Normal, 33, null, null));
        disks[1].Kind.Should().Be(NasDiskKind.M2);
        disks[1].State.Should().Be(NasDiskState.Normal);
    }

    [Fact]
    public void Parse_Should_ReportVolumes_NotTheFullyAllocatedPool()
    {
        IReadOnlyList<NasPool> pools = Full().Pools;

        pools.Should().ContainSingle();
        pools[0].Name.Should().Be("Volume 1");
        pools[0].Level.Should().Be("SHR-2");
        pools[0].State.Should().Be(NasPoolState.Normal);
        pools[0].DiskCount.Should().Be(4);
        pools[0].UsedPercent.Should().Be(40);
    }

    [Fact]
    public void Parse_Should_FallBackToTheSystemInfo()
    {
        NasSystemStatus status = SynologyParser.Parse(Json(UtilizationData), null, Json(SystemInfoData), null, null, null, null);

        status.Model.Should().Be("DS920+");
        status.OsVersion.Should().Be("DSM 7.2.2-72806");
        status.SystemTemperatureCelsius.Should().Be(45);
        status.Uptime.Should().Be(new TimeSpan(123, 45, 12));
    }

    [Fact]
    public void Parse_Should_LeaveMissingReadingsEmpty()
    {
        NasSystemStatus status = SynologyParser.Parse(Json("{}"), null, null, null, null, null, null);

        status.Pools.Should().BeEmpty();
        status.Disks.Should().BeEmpty();
        status.CpuPercent.Should().BeNull();
        status.MemoryTotalBytes.Should().BeNull();
        status.Firmware.Should().BeNull();
    }

    [Fact]
    public void Parse_Should_SkipAPoolWithoutAVolume()
    {
        JsonElement storage = Json("""{ "storagePools": [ { "id": "reuse_1", "status": "normal" } ], "volumes": [] }""");

        SynologyParser.Parse(Json(UtilizationData), null, null, storage, null, null, null).Pools.Should().BeEmpty();
    }

    [Fact]
    public void Parse_Should_TakeTheWorseOfVolumeAndPool_AndCountFailedDisks()
    {
        JsonElement storage = Json("""
            {
              "storagePools": [
                { "id": "reuse_1", "device_type": "raid_5", "status": "degraded", "disks": [ "a", "b", "c" ] },
                { "deploy_path": "volume_2", "status": "normal", "disk_failure_number": 1 }
              ],
              "volumes": [
                { "id": "volume_1", "vol_path": "/volume1", "pool_path": "reuse_1", "status": "normal", "size": { "total": 10, "used": 1 } },
                { "id": "volume_2", "num_id": 2, "status": "background", "device_type": "shr_with_1_disk_protect", "size": { "total": 10, "used": 1 } }
              ]
            }
            """);

        IReadOnlyList<NasPool> pools = SynologyParser.Parse(Json(UtilizationData), null, null, storage, null, null, null).Pools;

        pools[0].State.Should().Be(NasPoolState.Degraded);
        pools[0].Level.Should().Be("RAID 5");
        pools[1].Name.Should().Be("Volume 2");
        pools[1].State.Should().Be(NasPoolState.Degraded);
        pools[1].Level.Should().Be("SHR");
        pools[1].DiskCount.Should().BeNull();
    }

    [Theory]
    [InlineData("normal", NasPoolState.Normal)]
    [InlineData("crashed", NasPoolState.Corrupted)]
    [InlineData("degraded", NasPoolState.Degraded)]
    [InlineData("repairing", NasPoolState.Rebuilding)]
    [InlineData("rebuilding", NasPoolState.Rebuilding)]
    [InlineData("resyncing", NasPoolState.Rebuilding)]
    [InlineData("attention", NasPoolState.Warning)]
    [InlineData("warning", NasPoolState.Warning)]
    [InlineData("read_only", NasPoolState.Warning)]
    [InlineData("readonly", NasPoolState.Warning)]
    [InlineData("expanding", NasPoolState.Busy)]
    [InlineData("migrating", NasPoolState.Busy)]
    [InlineData("data_scrubbing", NasPoolState.Busy)]
    [InlineData("parity_checking", NasPoolState.Busy)]
    [InlineData("background", NasPoolState.Busy)]
    [InlineData("creating", NasPoolState.Busy)]
    [InlineData("deploying", NasPoolState.Busy)]
    [InlineData("converting", NasPoolState.Busy)]
    [InlineData("NORMAL", NasPoolState.Normal)]
    [InlineData("something_new", NasPoolState.Unknown)]
    [InlineData("", NasPoolState.Unknown)]
    public void PoolState_Should_MapByKeyword(string status, NasPoolState expected)
    {
        SynologyParser.PoolState(status).Should().Be(expected);
    }

    [Theory]
    [InlineData("normal", NasDiskState.Normal)]
    [InlineData("initialized", NasDiskState.Normal)]
    [InlineData("not_use", NasDiskState.Normal)]
    [InlineData("not_init", NasDiskState.Normal)]
    [InlineData("crashed", NasDiskState.Failure)]
    [InlineData("failing", NasDiskState.Failure)]
    [InlineData("system_partition_failed", NasDiskState.Failure)]
    [InlineData("warning", NasDiskState.Warning)]
    [InlineData("attention", NasDiskState.Warning)]
    [InlineData("locked", NasDiskState.Locked)]
    [InlineData("whatever", NasDiskState.Unknown)]
    public void DiskState_Should_MapByKeyword(string status, NasDiskState expected)
    {
        SynologyParser.DiskState(status).Should().Be(expected);
    }

    [Theory]
    [InlineData("normal", NasDiskState.Normal)]
    [InlineData("safe", NasDiskState.Normal)]
    [InlineData("attention", NasDiskState.Warning)]
    [InlineData("warning", NasDiskState.Warning)]
    [InlineData("abnormal", NasDiskState.Critical)]
    [InlineData("failing", NasDiskState.Critical)]
    [InlineData("damage", NasDiskState.Critical)]
    [InlineData("", null)]
    public void SmartState_Should_MapTheCachedSmartStatus(string status, NasDiskState? expected)
    {
        SynologyParser.SmartState(status).Should().Be(expected);
    }

    [Theory]
    [InlineData(NasDiskState.Failure, NasDiskState.Critical, NasDiskState.Failure)]
    [InlineData(NasDiskState.Warning, NasDiskState.Critical, NasDiskState.Critical)]
    [InlineData(NasDiskState.Locked, NasDiskState.Warning, NasDiskState.Warning)]
    [InlineData(NasDiskState.Normal, NasDiskState.Locked, NasDiskState.Locked)]
    [InlineData(NasDiskState.Unknown, NasDiskState.Normal, NasDiskState.Normal)]
    public void Worse_Should_PickTheMoreSeriousDiskState(NasDiskState a, NasDiskState b, NasDiskState expected)
    {
        SynologyParser.Worse(a, b).Should().Be(expected);
        SynologyParser.Worse(b, a).Should().Be(expected);
    }

    [Theory]
    [InlineData("""{ "id": "nvme0n1", "diskType": "SATA" }""", NasDiskKind.M2)]
    [InlineData("""{ "id": "sata1", "diskType": "M.2 SATA SSD", "isSsd": true }""", NasDiskKind.M2)]
    [InlineData("""{ "id": "sata1", "diskType": "SATA", "isSsd": true }""", NasDiskKind.Ssd)]
    [InlineData("""{ "id": "sata1", "diskType": "SATA", "isSsd": false }""", NasDiskKind.Hdd)]
    [InlineData("""{ "id": "usb1", "container": { "type": "usb" } }""", NasDiskKind.External)]
    [InlineData("""{ "id": "sdq", "container": { "type": "esata" } }""", NasDiskKind.External)]
    [InlineData("""{ "id": "sdx", "container": { "type": "ebox" } }""", NasDiskKind.Hdd)]
    public void DiskKind_Should_TellTheDisksApart(string disk, NasDiskKind expected)
    {
        SynologyParser.DiskKind(Json(disk)).Should().Be(expected);
    }

    [Fact]
    public void Parse_Should_WarnAboutBadSectors_AndKeepTheWorstState()
    {
        JsonElement storage = Json("""
            {
              "disks": [
                { "name": "Drive 1", "status": "normal", "smart_status": "normal", "exceed_bad_sector_thr": true },
                { "name": "Drive 2", "status": "normal", "below_remain_life_thr": true },
                { "name": "Drive 3", "status": "crashed", "smart_status": "abnormal", "exceed_bad_sector_thr": true },
                { "name": "Drive 4", "status": "normal", "smart_status": "failing" }
              ]
            }
            """);

        IReadOnlyList<NasDisk> disks = SynologyParser.Parse(Json(UtilizationData), null, null, storage, null, null, null).Disks;

        disks.Select(disk => disk.State).Should().Equal(
            NasDiskState.Warning, NasDiskState.Warning, NasDiskState.Failure, NasDiskState.Critical);
    }

    [Theory]
    [InlineData("/volume1", "Volume 1")]
    [InlineData("/volume12", "Volume 12")]
    public void Parse_Should_NameVolumesAfterTheirPath(string path, string expected)
    {
        JsonElement storage = Json($$"""{ "volumes": [ { "id": "volume_x", "vol_path": "{{path}}", "size": { "total": 1, "used": 0 } } ] }""");

        SynologyParser.Parse(Json(UtilizationData), null, null, storage, null, null, null).Pools[0].Name.Should().Be(expected);
    }

    [Theory]
    [InlineData("shr_with_2_disk_protect", "SHR-2")]
    [InlineData("shr_with_1_disk_protect", "SHR")]
    [InlineData("shr_without_disk_protect", "SHR (no protection)")]
    [InlineData("raid_5", "RAID 5")]
    [InlineData("raid_10", "RAID 10")]
    [InlineData("basic", "Basic")]
    public void Level_Should_PrettifyTheDeviceType(string deviceType, string expected)
    {
        SynologyParser.Level(deviceType).Should().Be(expected);
    }

    [Fact]
    public void Firmware_Should_ReadAnAvailableUpdate()
    {
        NasFirmware firmware = SynologyParser.Firmware(Json("""{ "update": { "available": true, "version": "DSM 7.2.2-72806 Update 4" } }"""));

        firmware.AvailableVersion.Should().Be("DSM 7.2.2-72806 Update 4");

        NasSystemStatus status = SynologyParser.Parse(Json(UtilizationData), Json(DsmInfoData), null, null, null, null, firmware);

        status.Firmware!.InstalledVersion.Should().Be("DSM 7.2.2-72806 Update 3");
        status.Firmware.UpdateAvailable.Should().BeTrue();
    }

    [Fact]
    public void Firmware_Should_ReadNoUpdate()
    {
        SynologyParser.Firmware(Json("""{ "update": { "available": false, "version": "" } }""")).AvailableVersion.Should().BeNull();
    }

    [Fact]
    public void Firmware_Should_ReadAReplyWithoutAnUpdateObject()
    {
        SynologyParser.Firmware(Json("""{ "available": true, "version": "DSM 7.3-80000" }""")).AvailableVersion.Should().Be("DSM 7.3-80000");
    }

    [Theory]
    [InlineData("123:45:12", 123 * 3600 + 45 * 60 + 12)]
    [InlineData("0:01:05", 65)]
    public void ParseUptime_Should_ReadHoursPastADay(string raw, int seconds)
    {
        SynologyParser.ParseUptime(raw).Should().Be(TimeSpan.FromSeconds(seconds));
    }

    [Fact]
    public void Parse_Should_ReadAConnectedUps_AndIgnoreAMissingOne()
    {
        SynologyParser.Parse(Json(UtilizationData), null, null, null, null, Json("""{ "usb_ups_connect": true, "model": "Back-UPS ES", "charge": "87" }"""), null)
            .Ups.Should().Be(new NasUps("Back-UPS ES", 87));

        SynologyParser.Parse(Json(UtilizationData), null, null, null, null, Json("""{ "usb_ups_connect": false, "model": "Back-UPS ES" }"""), null)
            .Ups.Should().BeNull();
    }

    [Fact]
    public void CpuPercent_Should_BeClamped()
    {
        JsonElement utilization = Json("""{ "cpu": { "user_load": 80, "system_load": 30, "other_load": 5 } }""");

        SynologyParser.Parse(utilization, null, null, null, null, null, null).CpuPercent.Should().Be(100);
    }

    [Fact]
    public void Apis_Should_ReadThePathAndVersions_AndCapTheVersion()
    {
        Dictionary<string, SynologyParser.Api> apis = SynologyParser.Apis(Json("""
            { "SYNO.API.Auth": { "path": "entry.cgi", "minVersion": 1, "maxVersion": 7 },
              "SYNO.Core.System": { "path": "entry.cgi", "minVersion": 2, "maxVersion": 3 } }
            """));

        SynologyParser.Version(apis["SYNO.API.Auth"], 6).Should().Be(6);
        SynologyParser.Version(apis["SYNO.Core.System"], 9).Should().Be(3);
        SynologyParser.Version(apis["SYNO.Core.System"], 1).Should().BeNull();
        SynologyParser.Version(apis["SYNO.API.Auth"], 1, exact: true).Should().Be(1);
        SynologyParser.Version(apis["SYNO.Core.System"], 1, exact: true).Should().BeNull();
    }
}
