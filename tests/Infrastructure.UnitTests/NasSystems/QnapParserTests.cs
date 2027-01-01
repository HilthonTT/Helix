using FluentAssertions;
using Helix.Application.Abstractions.NasSystems;
using Helix.Infrastructure.NasSystems;

namespace Infrastructure.UnitTests.NasSystems;

public class QnapParserTests
{
    internal const string SysInfo = """
        <?xml version="1.0" encoding="UTF-8" ?>
        <QDocRoot version="1.0">
          <authPassed><![CDATA[1]]></authPassed>
          <model><displayModelName><![CDATA[TS-464]]></displayModelName></model>
          <firmware><version><![CDATA[5.2.1]]></version><build><![CDATA[20241008]]></build></firmware>
          <func><ownContent><root>
            <server_name><![CDATA[vault]]></server_name>
            <serial_number><![CDATA[Q123]]></serial_number>
            <cpu_model><![CDATA[Intel Celeron N5105]]></cpu_model>
            <cpu_usage><![CDATA[12.3 %]]></cpu_usage>
            <cpu_tempc>48</cpu_tempc>
            <sys_tempc>36</sys_tempc>
            <total_memory><![CDATA[8000]]></total_memory>
            <free_memory><![CDATA[2000]]></free_memory>
            <uptime_day>3</uptime_day><uptime_hour>4</uptime_hour><uptime_min>5</uptime_min><uptime_sec>6</uptime_sec>
            <sysfan_count>2</sysfan_count>
            <sysfan1>612</sysfan1><sysfan1_stat>0</sysfan1_stat>
            <sysfan2>0</sysfan2><sysfan2_stat>-1</sysfan2_stat>
          </root></ownContent></func>
        </QDocRoot>
        """;

    internal const string Smart = """
        <QDocRoot>
          <Disk_Info>
            <entry><HDNo>1</HDNo><Model><![CDATA[WDC WD40EFRX]]></Model><Serial>WD-1</Serial><Health><![CDATA[OK]]></Health>
              <Temperature><oC>37</oC><oF>98</oF></Temperature><Capacity><![CDATA[4.00 TB]]></Capacity></entry>
            <entry><HDNo>2</HDNo><Model><![CDATA[Samsung 870]]></Model><Health>Warning</Health>
              <Temperature><oC>58</oC></Temperature><Capacity>1.82 TB</Capacity><hd_is_ssd>1</hd_is_ssd></entry>
            <entry><HDNo>3</HDNo><Model></Model><Health>--</Health><Temperature><oC></oC></Temperature></entry>
          </Disk_Info>
        </QDocRoot>
        """;

    internal const string Volumes = """
        <QDocRoot>
          <volumeList>
            <volume><volumeValue>1</volumeValue><volumeLabel><![CDATA[DataVol1]]></volumeLabel><volumeStat>Ready</volumeStat></volume>
            <volume><volumeValue>2</volumeValue><volumeStat>Degraded</volumeStat></volume>
          </volumeList>
          <volumeUseList>
            <volumeUse><volumeValue>1</volumeValue><total_size>4000000000000</total_size><free_size>1000000000000</free_size></volumeUse>
            <volumeUse><volumeValue>2</volumeValue><total_size>100</total_size><free_size>100</free_size></volumeUse>
            <volumeUse><volumeValue>9</volumeValue><total_size>5</total_size><free_size>1</free_size></volumeUse>
          </volumeUseList>
        </QDocRoot>
        """;

    internal const string Bandwidth = """
        <QDocRoot>
          <bandwidth_info>
            <item><id>eth0</id><name>Adapter 1</name><rx>5000</rx><tx>1000</tx></item>
            <item><id>eth1</id><name>Adapter 2</name><rx>500</rx><tx>0</tx></item>
          </bandwidth_info>
        </QDocRoot>
        """;

    [Fact]
    public void Parse_Should_ReadTheSystemFigures()
    {
        NasSystemStatus status = QnapParser.Parse(QnapParser.Load(SysInfo), null, null, null, null);

        status.Model.Should().Be("TS-464");
        status.DeviceName.Should().Be("vault");
        status.Serial.Should().Be("Q123");
        status.OsVersion.Should().Be("5.2.1 (20241008)");
        status.CpuModel.Should().Be("Intel Celeron N5105");
        status.CpuPercent.Should().Be(12.3);
        status.CpuTemperatureCelsius.Should().Be(48);
        status.SystemTemperatureCelsius.Should().Be(36);
        status.MemoryTotalBytes.Should().Be(8000L * 1024 * 1024);
        status.MemoryUsedBytes.Should().Be(6000L * 1024 * 1024);
        status.EffectiveMemoryPercent.Should().BeApproximately(75, 0.001);
        status.Uptime.Should().Be(new TimeSpan(3, 4, 5, 6));
        status.Firmware.Should().Be(new NasFirmware("5.2.1 (20241008)", null));
    }

    [Fact]
    public void Parse_Should_FlagAFanWhoseStatusIsMinusOne()
    {
        NasSystemStatus status = QnapParser.Parse(QnapParser.Load(SysInfo), null, null, null, null);

        status.Fans.Should().Equal(new NasFan("1", 612, false), new NasFan("2", 0, true));
    }

    [Fact]
    public void Parse_Should_ReadTheDisks_AndSkipEmptyBays()
    {
        NasSystemStatus status = QnapParser.Parse(QnapParser.Load(SysInfo), QnapParser.Load(Smart), null, null, null);

        status.Disks.Should().HaveCount(2);

        status.Disks[0].Should().Be(new NasDisk("1", "WDC WD40EFRX", "WD-1", NasDiskKind.Hdd, 4_000_000_000_000, NasDiskState.Normal, 37, null, null));
        status.Disks[1].Kind.Should().Be(NasDiskKind.Ssd);
        status.Disks[1].State.Should().Be(NasDiskState.Warning);
        status.Disks[1].TemperatureCelsius.Should().Be(58);
        status.Disks[1].SizeBytes.Should().Be(1_820_000_000_000);
    }

    [Fact]
    public void Parse_Should_ReadTheVolumes_AndSkipSystemReservedOnes()
    {
        NasSystemStatus status = QnapParser.Parse(QnapParser.Load(SysInfo), null, QnapParser.Load(Volumes), null, null);

        status.Pools.Should().Equal(
            new NasPool("DataVol1", null, NasPoolState.Normal, 4_000_000_000_000, 3_000_000_000_000, null),
            new NasPool("Volume 2", null, NasPoolState.Degraded, 100, 0, null));
    }

    [Fact]
    public void Parse_Should_SumTheAdapters_PerSecond()
    {
        NasSystemStatus status = QnapParser.Parse(QnapParser.Load(SysInfo), null, null, QnapParser.Load(Bandwidth), null);

        status.DownloadBytesPerSecond.Should().Be(1100);
        status.UploadBytesPerSecond.Should().Be(200);
    }

    [Fact]
    public void Parse_Should_ReadTheLegacyBandwidthShape()
    {
        const string legacy = """
            <QDocRoot><bandwidth_info>
              <eth_index_list>0,1</eth_index_list>
              <eth0><rx>50</rx><tx>10</tx></eth0>
              <eth1><rx>50</rx><tx>40</tx></eth1>
            </bandwidth_info></QDocRoot>
            """;

        NasSystemStatus status = QnapParser.Parse(QnapParser.Load(SysInfo), null, null, QnapParser.Load(legacy), null);

        status.DownloadBytesPerSecond.Should().Be(20);
        status.UploadBytesPerSecond.Should().Be(10);
    }

    [Fact]
    public void Parse_Should_LeaveOutWhatTheNasDidNotSay()
    {
        NasSystemStatus status = QnapParser.Parse(QnapParser.Load("<QDocRoot/>"), null, null, null, null);

        status.CpuPercent.Should().BeNull();
        status.Uptime.Should().BeNull();
        status.MemoryTotalBytes.Should().BeNull();
        status.Fans.Should().BeEmpty();
        status.Firmware.Should().BeNull();
    }

    [Theory]
    [InlineData("<QDocRoot><authPassed><![CDATA[0]]></authPassed></QDocRoot>", true)]
    [InlineData("<QDocRoot><authPassed>1</authPassed></QDocRoot>", false)]
    [InlineData("<QDocRoot/>", false)]
    public void IsSessionExpired_Should_ReadAuthPassed(string xml, bool expected)
    {
        QnapParser.IsSessionExpired(QnapParser.Load(xml)).Should().Be(expected);
    }

    [Fact]
    public void Load_Should_RefuseADocumentThatIsNotAQnapReply()
    {
        FluentActions.Invoking(() => QnapParser.Load("<html/>")).Should().Throw<FormatException>();
    }

    [Theory]
    [InlineData("OK", NasDiskState.Normal)]
    [InlineData("Good", NasDiskState.Normal)]
    [InlineData("Warning", NasDiskState.Warning)]
    [InlineData("Abnormal", NasDiskState.Failure)]
    [InlineData("--", NasDiskState.Unknown)]
    [InlineData(null, NasDiskState.Unknown)]
    public void DiskState_Should_MapHealthText(string? health, NasDiskState expected)
    {
        QnapParser.DiskState(health).Should().Be(expected);
    }

    [Fact]
    public void Load_Should_NotExpandEntities_ThatAServerDefines()
    {
        const string hostile = """
            <!DOCTYPE QDocRoot [<!ENTITY a "aaaaaaaaaa"><!ENTITY b "&a;&a;&a;&a;">]>
            <QDocRoot><authSid>&b;</authSid></QDocRoot>
            """;

        Action load = () => QnapParser.Load(hostile);

        load.Should().Throw<System.Xml.XmlException>();
    }
}
