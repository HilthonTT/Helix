using FluentAssertions;
using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Data;
using Helix.Application.Abstractions.NasSystems;
using Helix.Application.Core.Errors;
using Helix.Application.Core.NasSystems;
using Helix.Application.Features.NasSystems.Commands;
using Helix.Application.Features.NasSystems.Contracts;
using Helix.Application.Features.NasSystems.Queries;
using Helix.Domain.Drives;
using Helix.Domain.NasSystems;
using Helix.Domain.Users;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Application.UnitTests.Features.NasSystems;

public class NasSystemTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private readonly INasSystemRepository _repository = Substitute.For<INasSystemRepository>();
    private readonly IDriveRepository _drives = Substitute.For<IDriveRepository>();
    private readonly IDriveRouter _router = Substitute.For<IDriveRouter>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ILoggedInUser _loggedInUser = Substitute.For<ILoggedInUser>();
    private readonly INasSystemClient _client = Substitute.For<INasSystemClient>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();

    public NasSystemTests()
    {
        _loggedInUser.IsLoggedIn.Returns(true);
        _loggedInUser.UserId.Returns(UserId);
        _clock.UtcNow.Returns(new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc));
        _repository.GetAsync(UserId, Arg.Any<CancellationToken>()).Returns([]);
        _drives.GetAsNoTrackingAsync(UserId, Arg.Any<CancellationToken>()).Returns([]);
    }

    private void GivenDrives(params Drive[] drives) =>
        _drives.GetAsNoTrackingAsync(UserId, Arg.Any<CancellationToken>()).Returns([.. drives]);

    private static Drive DriveOn(string host, string letter, string username = "share", string password = "secret", DateTime? connected = null,
        DriveProtocol protocol = DriveProtocol.Smb)
    {
        var drive = Drive.Create(UserId, letter, host, $"Drive {letter}", username, password, protocol: protocol);

        if (connected is DateTime utc)
        {
            drive.MarkConnected(utc);
        }

        return drive;
    }

    private NasSystem GivenSystem(Guid? owner = null, string host = "192.168.1.20")
    {
        var system = NasSystem.Detected(owner ?? UserId, NasVendor.Qnap, host, 8080, false);

        _repository.GetByIdAsync(system.Id, Arg.Any<CancellationToken>()).Returns(system);

        return system;
    }

    private DetectNasSystems Detect() =>
        new(_repository, _drives, _router, _unitOfWork, _loggedInUser, _client, NullLogger<DetectNasSystems>.Instance);

    private UpdateNasSystem Update() => new(_repository, _unitOfWork, _loggedInUser, _client);

    [Fact]
    public async Task Detect_Should_AddANas_ForEveryDriveServerThatAnswersAsOne()
    {
        GivenDrives(DriveOn("nas.local", "Z"), DriveOn("NAS.local", "Y"), DriveOn("10.0.0.9", "X"));
        _client.DetectAsync("nas.local", false, Arg.Any<CancellationToken>()).Returns(new NasDetection(NasVendor.Qnap, 443, true));
        _client.DetectAsync("10.0.0.9", false, Arg.Any<CancellationToken>()).Returns((NasDetection?)null);

        Result<NasDetectionReport> result = await Detect().Handle(new DetectNasSystems.Request());

        NasSystem found = result.Value.Found.Should().ContainSingle().Subject;
        found.Host.Should().Be("nas.local");
        found.Name.Should().Be("nas.local");
        found.Vendor.Should().Be(NasVendor.Qnap);
        found.Port.Should().Be(443);
        found.UseHttps.Should().BeTrue();
        found.HasOwnCredentials.Should().BeFalse();
        _repository.Received(1).Insert(found);
        await _client.Received(2).DetectAsync(Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Detect_Should_NotProbeAServerThatIsAlreadyKnown()
    {
        NasSystem known = GivenSystem(host: "nas.local");
        known.Reach(8080, useHttps: false, allowPlainHttp: true);
        _repository.GetAsync(UserId, Arg.Any<CancellationToken>()).Returns([known]);
        GivenDrives(DriveOn("NAS.LOCAL", "Z"));

        Result<NasDetectionReport> result = await Detect().Handle(new DetectNasSystems.Request(Force: true));

        result.Value.Found.Should().BeEmpty();
        result.Value.Removed.Should().Be(0);
        await _client.DidNotReceiveWithAnyArgs().DetectAsync(default!, default, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Theory]
    [InlineData(NasVendor.Qnap, true, true)]
    [InlineData(NasVendor.Qnap, false, false)]
    [InlineData(NasVendor.Ugreen, true, false)]
    public async Task Detect_Should_SwitchAnUnencryptedNasToHttps_WhenTheSameKindOffersIt(NasVendor vendor, bool offersHttps, bool switched)
    {
        NasSystem known = GivenSystem(host: "nas.local");
        _repository.GetAsync(UserId, Arg.Any<CancellationToken>()).Returns([known]);
        GivenDrives(DriveOn("nas.local", "Z"));
        _client.DetectAsync("nas.local", false, Arg.Any<CancellationToken>())
            .Returns(new NasDetection(vendor, offersHttps ? 443 : 8080, offersHttps));

        await Detect().Handle(new DetectNasSystems.Request());

        known.UseHttps.Should().Be(switched);
        known.Port.Should().Be(switched ? 443 : 8080);
        await _unitOfWork.Received(switched ? 1 : 0).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public async Task Update_Should_AllowPlainHttp_OnlyWhenItWasAccepted(bool useHttps, bool accepted, bool allowed)
    {
        NasSystem system = GivenSystem();

        await Update().Handle(new UpdateNasSystem.Request(system.Id, null, useHttps, true, null, null, accepted));

        system.AllowsPlainHttp.Should().Be(allowed);
        NasCredentials.EndpointFor(system, []).AllowsPlainHttp.Should().Be(allowed);
    }

    [Fact]
    public async Task Detect_Should_RemoveANas_WhenNoDrivePointsAtItAnyMore()
    {
        NasSystem orphan = GivenSystem(host: "old-nas");
        _repository.GetAsync(UserId, Arg.Any<CancellationToken>()).Returns([orphan]);

        Result<NasDetectionReport> result = await Detect().Handle(new DetectNasSystems.Request());

        result.Value.Removed.Should().Be(1);
        _repository.Received(1).Remove(orphan);
        _client.Received(1).Forget(orphan.Id);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Detect_Should_KeepOneNasPerServer_PreferringTheOneWithItsOwnAccount()
    {
        NasSystem first = GivenSystem(host: "nas.local");
        NasSystem withAccount = GivenSystem(host: "NAS.local");
        withAccount.UseCredentials("admin", "root-pass");
        NasSystem third = GivenSystem(host: "nas.local");
        _repository.GetAsync(UserId, Arg.Any<CancellationToken>()).Returns([first, withAccount, third]);
        GivenDrives(DriveOn("nas.local", "Z"));

        Result<NasDetectionReport> result = await Detect().Handle(new DetectNasSystems.Request());

        result.Value.Removed.Should().Be(2);
        _repository.Received(1).Remove(first);
        _repository.Received(1).Remove(third);
        _repository.DidNotReceive().Remove(withAccount);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Detect_Should_ProbeTheAddressTheDriveIsReachedAt_WhenAwayFromHome()
    {
        Drive drive = DriveOn("192.168.1.6", "Z");
        drive.ReachAwayAt("100.68.211.81");
        GivenDrives(drive);
        _router.RouteAsync(drive, Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new DriveRoute("100.68.211.81", IsRemote: true)));
        _client.DetectAsync("100.68.211.81", false, Arg.Any<CancellationToken>()).Returns(new NasDetection(NasVendor.Qnap, 443, true));

        Result<NasDetectionReport> result = await Detect().Handle(new DetectNasSystems.Request());

        result.Value.Found.Should().ContainSingle().Which.Host.Should().Be("192.168.1.6");
        await _client.DidNotReceive().DetectAsync("192.168.1.6", Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Detect_Should_ProbeTheHomeAddress_WhenTheDriveCannotBeRouted()
    {
        Drive drive = DriveOn("192.168.1.6", "Z");
        drive.ReachAwayAt("100.68.211.81");
        GivenDrives(drive);
        _router.RouteAsync(drive, Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<DriveRoute>(DriveErrors.HostUnreachable("192.168.1.6")));

        await Detect().Handle(new DetectNasSystems.Request());

        await _client.Received(1).DetectAsync("192.168.1.6", false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Detect_Should_NotAskTheRouter_ForADriveWithoutAnAwayAddress()
    {
        GivenDrives(DriveOn("nas.local", "Z"));

        await Detect().Handle(new DetectNasSystems.Request());

        await _router.DidNotReceiveWithAnyArgs().RouteAsync(default!, default, default);
    }

    [Fact]
    public async Task Detect_Should_PassForceOnToTheClient()
    {
        GivenDrives(DriveOn("nas.local", "Z"));

        await Detect().Handle(new DetectNasSystems.Request(Force: true));

        await _client.Received(1).DetectAsync("nas.local", true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Credentials_Should_PutTheNasOwnAccountFirst_ThenTheDrivesMostRecentlyUsedFirst()
    {
        NasSystem system = GivenSystem(host: "nas.local");
        system.UseCredentials("admin", "root-pass");
        DateTime now = DateTime.UtcNow;

        Drive older = DriveOn("nas.local", "Z", "alice", "a", connected: now.AddDays(-2));
        Drive newer = DriveOn("NAS.local", "Y", "bob", "b", connected: now);
        Drive same = DriveOn("nas.local", "X", "bob", "b");
        Drive never = DriveOn("nas.local", "W", "carol", "c");
        Drive elsewhere = DriveOn("other", "V", "dave", "d");
        Drive nfs = DriveOn("nas.local", "U", "erin", "e", protocol: DriveProtocol.Nfs);

        IReadOnlyList<NasCredential> credentials = NasCredentials.For(system, [older, newer, same, never, elsewhere, nfs]);

        credentials.Select(credential => credential.Username).Should().Equal("admin", "bob", "alice", "carol");
    }

    [Fact]
    public void Credential_Should_KeepThePasswordOutOfItsText()
    {
        new NasCredential("admin", "secret").ToString().Should().NotContain("secret").And.NotContain("admin");
    }

    [Fact]
    public void Endpoint_Should_KeepHostAndPasswordOutOfItsText()
    {
        NasSystem system = GivenSystem();

        NasEndpoint endpoint = NasCredentials.EndpointFor(system, [DriveOn(system.Host, "Z", password: "secret")]);

        endpoint.ToString().Should().NotContain("secret").And.NotContain(system.Host);
    }

    [Fact]
    public async Task Update_Should_StoreAnAdministratorAccount_AndForgetTheSession()
    {
        NasSystem system = GivenSystem();

        Result<NasSystem> result = await Update()
            .Handle(new UpdateNasSystem.Request(system.Id, null, true, false, " admin ", "root-pass"));

        result.IsSuccess.Should().BeTrue();
        system.Port.Should().Be(443);
        system.UseHttps.Should().BeTrue();
        system.Username.Should().Be("admin");
        system.Password.Should().Be("root-pass");
        _client.Received(1).Forget(system.Id);
    }

    [Fact]
    public async Task Update_Should_KeepThePassword_WhenTheSameAccountIsSavedWithoutOne()
    {
        NasSystem system = GivenSystem();
        system.UseCredentials("admin", "root-pass");

        Result<NasSystem> result = await Update()
            .Handle(new UpdateNasSystem.Request(system.Id, 8080, false, false, "admin", null));

        result.IsSuccess.Should().BeTrue();
        system.Password.Should().Be("root-pass");
    }

    [Fact]
    public async Task Update_Should_RefuseANewAccountWithoutAPassword()
    {
        NasSystem system = GivenSystem();
        system.UseCredentials("admin", "root-pass");

        Result<NasSystem> result = await Update()
            .Handle(new UpdateNasSystem.Request(system.Id, null, false, false, "other", ""));

        result.Error.Should().Be(NasSystemErrors.CredentialsRequired);
        system.Username.Should().Be("admin");
    }

    [Fact]
    public async Task Update_Should_GoBackToTheDrivesAccounts()
    {
        NasSystem system = GivenSystem();
        system.UseCredentials("admin", "root-pass");

        Result<NasSystem> result = await Update()
            .Handle(new UpdateNasSystem.Request(system.Id, null, false, true, null, null));

        result.IsSuccess.Should().BeTrue();
        system.HasOwnCredentials.Should().BeFalse();
        system.Password.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(70000)]
    public async Task Update_Should_RefuseAPortOutOfRange(int port)
    {
        NasSystem system = GivenSystem();

        Result<NasSystem> result = await Update()
            .Handle(new UpdateNasSystem.Request(system.Id, port, false, true, null, null));

        result.Error.Should().Be(NasSystemErrors.InvalidPort);
    }

    [Fact]
    public async Task Update_Should_RefuseSomeoneElsesNas()
    {
        NasSystem system = GivenSystem(owner: Guid.NewGuid());

        Result<NasSystem> result = await Update()
            .Handle(new UpdateNasSystem.Request(system.Id, null, false, true, null, null));

        result.Error.Should().Be(AuthenticationErrors.InvalidPermissions);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task Power_Should_RefuseAnUndefinedAction()
    {
        NasSystem system = GivenSystem();

        Result result = await new PowerNasSystem(_repository, _drives, _router, _loggedInUser, _client, NullLogger<PowerNasSystem>.Instance)
            .Handle(new PowerNasSystem.Request(system.Id, (NasPowerAction)7));

        result.Error.Should().Be(ValidationErrors.MissingFields);
        await _client.DidNotReceiveWithAnyArgs().PowerAsync(default!, default);
    }

    [Fact]
    public async Task GetStatus_Should_SignInWithTheDrivesAccounts_AndAttachTheHealthIssues()
    {
        NasSystem system = GivenSystem();
        GivenDrives(DriveOn(system.Host, "Z", "share", "secret"));

        var status = new NasSystemStatus
        {
            Disks = [new NasDisk("1", "IronWolf", null, NasDiskKind.Hdd, null, NasDiskState.Failure, 41, null, null)],
        };

        _client.GetStatusAsync(
                Arg.Is<NasEndpoint>(endpoint => endpoint.Id == system.Id && endpoint.Credentials.Single().Username == "share"),
                Arg.Any<CancellationToken>())
            .Returns(Result.Success(status));

        Result<NasSystemReport> result = await new GetNasSystemStatus(_repository, _drives, _router, _unitOfWork, _loggedInUser, _client, _clock)
            .Handle(new GetNasSystemStatus.Request(system.Id));

        result.Value.Issues.Should().ContainSingle().Which.Kind.Should().Be(NasIssueKind.DiskFailing);
        result.Value.MeasuredOnUtc.Should().Be(_clock.UtcNow);
    }

    [Fact]
    public async Task GetStatus_Should_ReadTheNasAtItsAwayAddress_WhenTheDriveIsRoutedThere()
    {
        NasSystem system = GivenSystem(host: "192.168.1.6");
        Drive drive = DriveOn("192.168.1.6", "Z");
        drive.ReachAwayAt("100.68.211.81");
        GivenDrives(drive);
        _router.RouteAsync(drive, Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new DriveRoute("100.68.211.81", IsRemote: true)));
        _client.GetStatusAsync(Arg.Any<NasEndpoint>(), Arg.Any<CancellationToken>()).Returns(Result.Success(new NasSystemStatus()));

        await new GetNasSystemStatus(_repository, _drives, _router, _unitOfWork, _loggedInUser, _client, _clock)
            .Handle(new GetNasSystemStatus.Request(system.Id));

        await _client.Received(1).GetStatusAsync(
            Arg.Is<NasEndpoint>(endpoint => endpoint.Host == "100.68.211.81" && endpoint.Id == system.Id),
            Arg.Any<CancellationToken>());
    }

    private NasSystem GivenHttpsSystem()
    {
        var system = NasSystem.Detected(UserId, NasVendor.Synology, "nas.local", 5001, true);

        _repository.GetByIdAsync(system.Id, Arg.Any<CancellationToken>()).Returns(system);
        _repository.GetAsNoTrackingAsync(UserId, Arg.Any<CancellationToken>()).Returns([system]);

        return system;
    }

    [Fact]
    public async Task GetHealth_Should_RecordTheCertificate_TheFirstTimeTheNasAnswers()
    {
        NasSystem system = GivenHttpsSystem();
        _client.GetStatusAsync(Arg.Any<NasEndpoint>(), Arg.Any<CancellationToken>()).Returns(Result.Success(new NasSystemStatus()));
        _client.CertificateOf(Arg.Any<NasEndpoint>()).Returns("AA");

        var handler = new GetNasHealth(_repository, _drives, _router, _unitOfWork, _loggedInUser, _client);
        await handler.Handle();
        await handler.Handle();

        system.TrustedCertificateFor("NAS.local", 5001).Should().Be("AA");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _client.Received(1).GetStatusAsync(
            Arg.Is<NasEndpoint>(endpoint => endpoint.TrustedCertificate == "AA"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetHealth_Should_NotRecordACertificate_WhenTheNasDidNotAnswer()
    {
        NasSystem system = GivenHttpsSystem();
        _client.GetStatusAsync(Arg.Any<NasEndpoint>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<NasSystemStatus>(NasApiErrors.SignInRejected));
        _client.CertificateOf(Arg.Any<NasEndpoint>()).Returns("AA");

        await new GetNasHealth(_repository, _drives, _router, _unitOfWork, _loggedInUser, _client).Handle();

        system.TrustedCertificates.Should().BeEmpty();
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task TrustCertificate_Should_ReplaceOnlyTheOneForThatAddress()
    {
        NasSystem system = GivenHttpsSystem();
        system.TrustCertificate("nas.local", 5001, "AA");
        system.TrustCertificate("100.68.211.81", 5001, "BB");

        Result result = await new TrustNasCertificate(
                _repository, _drives, _router, _unitOfWork, _loggedInUser, NullLogger<TrustNasCertificate>.Instance)
            .Handle(new TrustNasCertificate.Request(system.Id, "CC"));

        result.IsSuccess.Should().BeTrue();
        system.TrustedCertificateFor("nas.local", 5001).Should().Be("CC");
        system.TrustedCertificateFor("100.68.211.81", 5001).Should().Be("BB");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TrustCertificate_Should_RefuseSomeoneElsesNas()
    {
        NasSystem system = GivenSystem(owner: Guid.NewGuid());

        Result result = await new TrustNasCertificate(
                _repository, _drives, _router, _unitOfWork, _loggedInUser, NullLogger<TrustNasCertificate>.Instance)
            .Handle(new TrustNasCertificate.Request(system.Id, "CC"));

        result.Error.Should().Be(AuthenticationErrors.InvalidPermissions);
        system.TrustedCertificates.Should().BeEmpty();
    }

    [Fact]
    public async Task GetHealth_Should_ReportAnUnreachableNas_WithoutFailingTheOthers()
    {
        var reachable = NasSystem.Detected(UserId, NasVendor.Qnap, "10.0.0.1", 8080, false);
        var offline = NasSystem.Detected(UserId, NasVendor.Ugreen, "10.0.0.2", 9999, false);

        _repository.GetAsNoTrackingAsync(UserId, Arg.Any<CancellationToken>()).Returns([offline, reachable]);
        _client.GetStatusAsync(Arg.Is<NasEndpoint>(e => e.Id == reachable.Id), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new NasSystemStatus()));
        _client.GetStatusAsync(Arg.Is<NasEndpoint>(e => e.Id == offline.Id), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<NasSystemStatus>(NasApiErrors.Unreachable));

        Result<List<NasSystemHealth>> result = await new GetNasHealth(_repository, _drives, _router, _unitOfWork, _loggedInUser, _client).Handle();

        result.Value.Select(health => health.Name).Should().Equal("10.0.0.1", "10.0.0.2");
        result.Value[0].IsReachable.Should().BeTrue();
        result.Value[1].IsReachable.Should().BeFalse();
        result.Value[1].Error.Should().Be(NasApiErrors.Unreachable);
    }
}
