using FluentAssertions;
using Helix.Application.Abstractions.NasSystems;
using Helix.Infrastructure.NasSystems;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Infrastructure.UnitTests.NasSystems;

public class UgreenParserTests
{
    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static readonly JsonElement Machine = Json("""
        {
          "common": { "model": "DXP4800 Plus", "serial": "UG1", "system_version": "1.3.0.1234" },
          "hardware": {
            "cpu": [ { "model": "Intel Pentium Gold 8505" } ],
            "ups": [ { "model": "Back-UPS", "vendor": "APC", "power_free": "87%" } ]
          }
        }
        """);

    private static readonly JsonElement Stats = Json("""
        {
          "overview": {
            "cpu": [ { "used_percent": 7.6, "temp": "51" } ],
            "mem": [ { "used_percent": "40%" } ],
            "cpu_fan": [ { "speed": 1400, "status": 1 } ],
            "device_fan": [ { "speed": 800, "status": 1 }, { "speed": 0, "status": 0 } ]
          },
          "mem": { "structure": { "total": 8589934592, "used": 3435973837 } },
          "disk": { "series": [ { "name": "overview" }, { "temperature": 34.5 }, { "temperature": 57 } ] }
        }
        """);

    private static readonly JsonElement Pools = Json("""
        { "result": [
          { "name": "pool1", "label": "Storage", "level": "raid5", "status": 3, "total": 1000, "used": 950, "total_disk_num": 4 },
          { "name": "pool2", "status": 0, "total": 500, "free": 400 }
        ] }
        """);

    private static readonly JsonElement Disks = Json("""
        { "result": [
          { "slot": "sata1", "brand": "Seagate", "model": "IronWolf ST8000", "serial": "S1", "type": 0, "size": 8000000000000, "status": 1, "power_on_hours": 12034 },
          { "slot": "nvme1", "model": "Samsung 990", "type": 2, "size": 1000000000000, "status": 4 }
        ] }
        """);

    [Fact]
    public void Parse_Should_ReadTheSystemFigures()
    {
        NasSystemStatus status = UgreenParser.Parse(
            Machine,
            Json("""{ "dev_name": "nas", "total_run_time": 90061 }"""),
            Stats,
            Json("""{ "series": [ { "send_rate": 1200, "recv_rate": 34000 } ] }"""),
            null, null, null, null);

        status.Model.Should().Be("DXP4800 Plus");
        status.OsVersion.Should().Be("1.3.0.1234");
        status.CpuModel.Should().Be("Intel Pentium Gold 8505");
        status.DeviceName.Should().Be("nas");
        status.Uptime.Should().Be(TimeSpan.FromSeconds(90061));
        status.CpuPercent.Should().Be(7.6);
        status.CpuTemperatureCelsius.Should().Be(51);
        status.MemoryPercent.Should().Be(40);
        status.MemoryTotalBytes.Should().Be(8589934592);
        status.UploadBytesPerSecond.Should().Be(1200);
        status.DownloadBytesPerSecond.Should().Be(34000);
        status.Ups.Should().Be(new NasUps("Back-UPS", 87));
        status.Fans.Select(fan => fan.Name).Should().Equal("CPU", "1", "2");
    }

    [Fact]
    public void Parse_Should_MapPoolCodes_AndFallBackToFreeSpace()
    {
        NasSystemStatus status = UgreenParser.Parse(Machine, null, null, null, Pools, null, null, null);

        status.Pools.Should().Equal(
            new NasPool("Storage", "raid5", NasPoolState.Degraded, 1000, 950, 4),
            new NasPool("pool2", null, NasPoolState.Normal, 500, 100, null));
    }

    [Fact]
    public void Parse_Should_ReadDisks_WithTemperatureAndSleepFromTheirOwnEndpoints()
    {
        JsonElement temperatures = Json("""{ "disk_list": [ { "is_sleep": 1 }, { "is_sleep": false } ] }""");

        NasSystemStatus status = UgreenParser.Parse(Machine, null, Stats, null, null, Disks, temperatures, null);

        status.Disks.Should().HaveCount(2);
        status.Disks[0].Should().Be(new NasDisk("1", "Seagate IronWolf ST8000", "S1", NasDiskKind.Hdd, 8000000000000, NasDiskState.Normal, 34.5, 12034, true));
        status.Disks[1].Slot.Should().Be("M.2-1");
        status.Disks[1].Kind.Should().Be(NasDiskKind.M2);
        status.Disks[1].State.Should().Be(NasDiskState.Failure);
        status.Disks[1].TemperatureCelsius.Should().Be(57);
        status.Disks[1].IsSleeping.Should().BeFalse();
    }

    [Fact]
    public void Firmware_Should_ReadTheVersions_AndIgnoreAFailedCheck()
    {
        UgreenParser.Firmware(Json("""{ "current_version": "1.3.0", "remote_base": { "versionName": "1.4.0" } }"""))
            .Should().Be(new NasFirmware("1.3.0", "1.4.0"));

        UgreenParser.Firmware(Json("""{ "request_failed_reason": 3, "current_version": "1.3.0" }"""))
            .Should().BeNull();
    }

    [Theory]
    [InlineData(0, NasPoolState.Normal)]
    [InlineData(3, NasPoolState.Degraded)]
    [InlineData(4, NasPoolState.Corrupted)]
    [InlineData(9, NasPoolState.Rebuilding)]
    [InlineData(6, NasPoolState.Busy)]
    [InlineData(99, NasPoolState.Unknown)]
    public void PoolState_Should_MapTheUgosCodes(int code, NasPoolState expected)
    {
        UgreenParser.PoolState(code).Should().Be(expected);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Encrypt_Should_ProduceWhatThePrivateKeyDecrypts(bool asPem)
    {
        using RSA rsa = RSA.Create(2048);

        string key = asPem
            ? Convert.ToBase64String(Encoding.UTF8.GetBytes(rsa.ExportSubjectPublicKeyInfoPem()))
            : Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo());

        string? cipher = UgreenClient.Encrypt(key, "pässword");

        cipher.Should().NotBeNull();
        Encoding.UTF8.GetString(rsa.Decrypt(Convert.FromBase64String(cipher!), RSAEncryptionPadding.Pkcs1)).Should().Be("pässword");
    }

    [Fact]
    public void Encrypt_Should_GiveUpOnAKeyItCannotRead()
    {
        UgreenClient.Encrypt("not a key", "x").Should().BeNull();
    }

    [Fact]
    public void Encrypt_Should_GiveUp_WhenTheKeyIsWeak_OrTooSmallForThePassword()
    {
        using RSA weak = RSA.Create(512);
        using RSA small = RSA.Create(1024);

        UgreenClient.Encrypt(Convert.ToBase64String(weak.ExportSubjectPublicKeyInfo()), "x").Should().BeNull();
        UgreenClient.Encrypt(Convert.ToBase64String(small.ExportSubjectPublicKeyInfo()), new string('x', 200)).Should().BeNull();
    }
}
