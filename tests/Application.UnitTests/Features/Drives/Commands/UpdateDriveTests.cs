using FluentAssertions;
using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Data;
using Helix.Application.Core.Errors;
using Helix.Application.Features.Drives.Commands;
using Helix.Application.Features.Drives.Contracts;
using Helix.Application.Features.Drives.Queries;
using Helix.Domain.Drives;
using NSubstitute;

namespace Application.UnitTests.Features.Drives.Commands;

public sealed class UpdateDriveTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly UpdateDrive.Request Request = new(
        Guid.NewGuid(),
        "Z",
        "192.168.0.1",
        "Name",
        "Username",
        "Password");

    private static readonly Drive DummyDrive = Drive.Create(
        UserId,
        "L",
        "192.168.0.1",
        "Name",
        "Username",
        "Password");

    private readonly UpdateDrive _updateDrive;

    private readonly IDriveRepository _driveRepositoryMock;
    private readonly IUnitOfWork _unitOfWorkMock;
    private readonly ILoggedInUser _loggedInUserMock;
    private readonly INasConnector _nasConnectorMock;
    private readonly IDriveMonitor _driveMonitorMock;

    public UpdateDriveTests()
    {
        _driveRepositoryMock = Substitute.For<IDriveRepository>();
        _unitOfWorkMock = Substitute.For<IUnitOfWork>();
        _loggedInUserMock = Substitute.For<ILoggedInUser>();

        _nasConnectorMock = Substitute.For<INasConnector>();
        _nasConnectorMock.GetConnectedLetters().Returns([]);

        _driveMonitorMock = Substitute.For<IDriveMonitor>();
        _driveMonitorMock.Suppress(Arg.Any<IEnumerable<string>>()).Returns(Substitute.For<IDisposable>());

        _updateDrive = new(_driveRepositoryMock, _unitOfWorkMock, _loggedInUserMock, _nasConnectorMock, _driveMonitorMock);
    }

    private Drive Editing(Drive drive, params Drive[] others)
    {
        _loggedInUserMock.UserId.Returns(UserId);
        _loggedInUserMock.IsLoggedIn.Returns(true);

        _driveRepositoryMock.GetByIdAsync(drive.Id).Returns(drive);
        _driveRepositoryMock.GetAsync(UserId, Arg.Any<CancellationToken>()).Returns([drive, .. others]);

        return drive;
    }

    private static UpdateDrive.Request NewCredentialsFor(Drive drive, bool applyToServer) => new(
        drive.Id,
        drive.Letter,
        drive.Host,
        drive.Name,
        "admin",
        "new-password",
        ApplyCredentialsToServer: applyToServer);

    [Fact]
    public async Task Handle_Should_GiveTheOtherDrivesOnTheServerTheNewCredentials_WhenAsked()
    {
        Drive sibling = Drive.Create(UserId, "M", "192.168.0.1", "Media", "Username", "Password");
        Drive elsewhere = Drive.Create(UserId, "N", "192.168.0.2", "Other", "Username", "Password");
        Drive drive = Editing(Drive.Create(UserId, "L", "192.168.0.1", "Name", "Username", "Password"), sibling, elsewhere);

        Result result = await _updateDrive.Handle(NewCredentialsFor(drive, applyToServer: true));

        result.IsSuccess.Should().BeTrue();
        sibling.Username.Should().Be("admin");
        sibling.Password.Should().Be("new-password");
        elsewhere.Password.Should().Be("Password");
    }

    [Fact]
    public async Task Handle_Should_LeaveTheOtherDrivesAlone_WhenTheEditedDriveIsNfs()
    {
        Drive sibling = Drive.Create(UserId, "M", "192.168.0.1", "Media", "Username", "Password");
        Drive drive = Editing(
            Drive.Create(UserId, "L", "192.168.0.1", "/volume1/media", "", "", protocol: DriveProtocol.Nfs),
            sibling);

        Result result = await _updateDrive.Handle(new UpdateDrive.Request(
            drive.Id,
            drive.Letter,
            drive.Host,
            drive.Name,
            "",
            "",
            ApplyCredentialsToServer: true,
            Protocol: DriveProtocol.Nfs));

        result.IsSuccess.Should().BeTrue();
        sibling.Username.Should().Be("Username");
        sibling.Password.Should().Be("Password");
    }

    [Fact]
    public async Task Handle_Should_LeaveTheOtherDrivesOnTheServerAlone_WhenNotAsked()
    {
        Drive sibling = Drive.Create(UserId, "M", "192.168.0.1", "Media", "Username", "Password");
        Drive drive = Editing(Drive.Create(UserId, "L", "192.168.0.1", "Name", "Username", "Password"), sibling);

        await _updateDrive.Handle(NewCredentialsFor(drive, applyToServer: false));

        drive.Password.Should().Be("new-password");
        sibling.Password.Should().Be("Password");
    }

    [Fact]
    public async Task Handle_Should_PinTheDriveToItsHomeNetwork()
    {
        Drive drive = Editing(Drive.Create(UserId, "L", "192.168.0.1", "Name", "Username", "Password"));

        await _updateDrive.Handle(NewCredentialsFor(drive, applyToServer: false) with
        {
            HomeNetworkId = "gateway:aa",
            HomeNetworkName = "Home",
        });

        drive.HomeNetworkId.Should().Be("gateway:aa");
        drive.HomeNetworkName.Should().Be("Home");
    }

    [Fact]
    public async Task Handle_Should_UnpinTheDrive_WhenNoNetworkIsGiven()
    {
        Drive drive = Drive.Create(UserId, "L", "192.168.0.1", "Name", "Username", "Password");
        drive.PinToNetwork("gateway:aa", "Home");
        Editing(drive);

        await _updateDrive.Handle(NewCredentialsFor(drive, applyToServer: false));

        drive.HomeNetworkId.Should().BeNull();
        drive.HomeNetworkName.Should().BeNull();
    }

    [Fact]
    public async Task Handle_Should_UnmountTheOldLetter_WhenTheLetterChangesWhileMounted()
    {
        Drive drive = Drive.Create(UserId, "L", "192.168.0.1", "Name", "Username", "Password");

        _loggedInUserMock.UserId.Returns(UserId);
        _loggedInUserMock.IsLoggedIn.Returns(true);

        _driveRepositoryMock.GetByIdAsync(Request.DriveId).Returns(drive);
        _driveRepositoryMock.IsLetterUniqueAsync(Request.Letter, UserId).Returns(true);

        _nasConnectorMock.GetConnectedLetters().Returns(new HashSet<string>(["L"]));
        _nasConnectorMock.IsMountedFrom(Arg.Is<Drive>(d => d.Letter == "L")).Returns(true);
        _nasConnectorMock.DisconnectAsync(Arg.Any<Drive>()).Returns(Result.Success());

        Result result = await _updateDrive.Handle(Request);

        result.IsSuccess.Should().BeTrue();
        await _nasConnectorMock.Received(1).DisconnectAsync(drive);
        _driveMonitorMock.Received(1).Suppress(Arg.Is<IEnumerable<string>>(letters => letters.Contains("L")));
    }

    [Fact]
    public async Task Handle_Should_Unmount_WhenMountedThroughTheAddressForAwayThatIsBeingChanged()
    {
        Drive drive = Drive.Create(UserId, "L", "192.168.0.1", "Name", "Username", "Password");
        drive.ReachAwayAt("old.tailnet.ts.net");
        Editing(drive);

        _nasConnectorMock.IsMountedFrom(Arg.Is<Drive>(d => d.RemoteHost == "old.tailnet.ts.net")).Returns(true);
        _nasConnectorMock.IsMountedFrom(Arg.Is<Drive>(d => d.RemoteHost == null)).Returns(false);
        _nasConnectorMock.DisconnectAsync(Arg.Any<Drive>()).Returns(Result.Success());

        Result result = await _updateDrive.Handle(
            NewCredentialsFor(drive, applyToServer: false) with { RemoteHost = "new.tailnet.ts.net" });

        result.IsSuccess.Should().BeTrue();
        await _nasConnectorMock.Received(1).DisconnectAsync(drive);
        drive.RemoteHost.Should().Be("new.tailnet.ts.net");
    }

    [Fact]
    public async Task Handle_Should_NotUnmount_WhenTheAddressForAwayChangesButTheMountIsThroughHome()
    {
        Drive drive = Drive.Create(UserId, "L", "192.168.0.1", "Name", "Username", "Password");
        drive.ReachAwayAt("old.tailnet.ts.net");
        Editing(drive);

        _nasConnectorMock.IsMountedFrom(Arg.Any<Drive>()).Returns(true);

        Result result = await _updateDrive.Handle(
            NewCredentialsFor(drive, applyToServer: false) with { RemoteHost = "new.tailnet.ts.net" });

        result.IsSuccess.Should().BeTrue();
        await _nasConnectorMock.DidNotReceive().DisconnectAsync(Arg.Any<Drive>());
    }

    [Fact]
    public async Task Handle_Should_NotUnmount_WhenTheLetterIsUnchanged()
    {
        Drive drive = Drive.Create(UserId, "L", "192.168.0.1", "Name", "Username", "Password");

        _loggedInUserMock.UserId.Returns(UserId);
        _loggedInUserMock.IsLoggedIn.Returns(true);

        _driveRepositoryMock.GetByIdAsync(Request.DriveId).Returns(drive);
        _nasConnectorMock.GetConnectedLetters().Returns(new HashSet<string>(["L"]));
        _nasConnectorMock.IsMountedFrom(Arg.Is<Drive>(d => d.Letter == "L")).Returns(true);

        Result result = await _updateDrive.Handle(Request with { Letter = "l" });

        result.IsSuccess.Should().BeTrue();
        await _nasConnectorMock.DidNotReceive().DisconnectAsync(Arg.Any<Drive>());
    }

    [Fact]
    public async Task Handle_Should_ReturnError_WhenLetterIsNotASingleCharacter()
    {
        _loggedInUserMock.UserId.Returns(UserId);
        _loggedInUserMock.IsLoggedIn.Returns(true);

        _driveRepositoryMock.IsLetterUniqueAsync(Arg.Is<string>(e => e == Request.Letter), _loggedInUserMock.UserId)
            .Returns(true);

        UpdateDrive.Request invalidRequest = Request with { Letter = "LE" };

        Result result = await _updateDrive.Handle(invalidRequest);

        result.Error.Should().Be(DriveErrors.NotALetter);
    }

    [Fact]
    public async Task Handle_Should_ReturnError_WhenLetterIsNotUnique()
    {
        _loggedInUserMock.UserId.Returns(UserId);
        _loggedInUserMock.IsLoggedIn.Returns(true);

        _driveRepositoryMock.GetByIdAsync(Request.DriveId)
            .Returns(DummyDrive);

        _driveRepositoryMock.IsLetterUniqueAsync(Arg.Is<string>(e => e == Request.Letter), _loggedInUserMock.UserId)
            .Returns(false);

        UpdateDrive.Request invalidRequest = Request with { Letter = "A" };

        Result result = await _updateDrive.Handle(invalidRequest);

        result.Error.Should().Be(DriveErrors.LetterNotUnique(invalidRequest.Letter));
    }

    [Theory]
    [InlineData("")]
    [InlineData("999.999.999.999")]
    [InlineData("256.256.256.256")]
    [InlineData("192.168.1.1.1")]
    [InlineData("192.168.1")]
    [InlineData("nas local")]
    [InlineData("-nas")]
    [InlineData("nas-")]
    [InlineData("nas..local")]
    [InlineData("fd00:::5")]
    public async Task Handle_Should_ReturnError_WhenHostFormatIsInvalid(string invalidHost)
    {
        _loggedInUserMock.UserId.Returns(UserId);
        _loggedInUserMock.IsLoggedIn.Returns(true);

        _driveRepositoryMock.GetByIdAsync(Request.DriveId)
            .Returns(DummyDrive);

        _driveRepositoryMock.IsLetterUniqueAsync(Arg.Is<string>(e => e == Request.Letter), _loggedInUserMock.UserId)
            .Returns(true);

        UpdateDrive.Request invalidRequest = Request with { Host = invalidHost };

        Result result = await _updateDrive.Handle(invalidRequest);

        result.Error.Should().Be(ValidationErrors.InvalidHost);
    }

    [Theory]
    [InlineData("192.168.1.1")]
    [InlineData("10.0.0.1")]
    [InlineData("127.0.0.1")]
    [InlineData("8.8.8.8")]
    [InlineData("255.255.255.255")]
    [InlineData("0.0.0.0")]
    [InlineData("nas.local")]
    [InlineData("MYNAS")]
    [InlineData("nas_01.example.com")]
    [InlineData("abc.def.ghi.jkl")]
    [InlineData("fd00::5")]
    [InlineData("[fd00::5]")]
    public async Task Handle_Should_ReturnSuccess_WhenHostFormatIsValid(string validHost)
    {
        _loggedInUserMock.UserId.Returns(UserId);
        _loggedInUserMock.IsLoggedIn.Returns(true);

        _driveRepositoryMock.GetByIdAsync(Request.DriveId)
            .Returns(DummyDrive);

        _driveRepositoryMock.IsLetterUniqueAsync(Arg.Is<string>(e => e == Request.Letter), _loggedInUserMock.UserId)
            .Returns(true);

        UpdateDrive.Request validRequest = Request with { Host = validHost };

        Result result = await _updateDrive.Handle(validRequest);

        result.IsSuccess.Should().BeTrue();
    }


    [Fact]
    public async Task Handle_Should_KeepTheOldLetter_WhenTheUnmountFails()
    {
        Drive drive = Drive.Create(UserId, "L", "192.168.0.1", "Name", "Username", "Password");
        Error unmountError = DriveErrors.FailedToDisconnect("The device is in use.");

        _loggedInUserMock.UserId.Returns(UserId);
        _loggedInUserMock.IsLoggedIn.Returns(true);

        _driveRepositoryMock.GetByIdAsync(Request.DriveId).Returns(drive);
        _driveRepositoryMock.IsLetterUniqueAsync(Request.Letter, UserId).Returns(true);

        _nasConnectorMock.GetConnectedLetters().Returns(new HashSet<string>(["L"]));
        _nasConnectorMock.IsMountedFrom(Arg.Is<Drive>(d => d.Letter == "L")).Returns(true);
        _nasConnectorMock.DisconnectAsync(Arg.Any<Drive>()).Returns(Result.Failure(unmountError));

        Result result = await _updateDrive.Handle(Request);

        result.Error.Should().Be(unmountError);
        drive.Letter.Should().Be("L");
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_RefuseALetter_MountedBySomethingElse()
    {
        Drive drive = Drive.Create(UserId, "L", "192.168.0.1", "Name", "Username", "Password");

        _loggedInUserMock.UserId.Returns(UserId);
        _loggedInUserMock.IsLoggedIn.Returns(true);

        _driveRepositoryMock.GetByIdAsync(Request.DriveId).Returns(drive);
        _driveRepositoryMock.IsLetterUniqueAsync(Request.Letter, UserId).Returns(true);

        _nasConnectorMock.GetConnectedLetters().Returns(new HashSet<string>(["Z"]));
        _nasConnectorMock.IsMountedFrom(Arg.Any<Drive>()).Returns(false);

        Result result = await _updateDrive.Handle(Request);

        result.Error.Should().Be(DriveErrors.LetterInUse(Request.Letter));
    }

    [Fact]
    public async Task Handle_Should_AcceptALetter_AlreadyMountedFromTheSameShare()
    {
        Drive drive = Drive.Create(UserId, "L", "192.168.0.1", "Name", "Username", "Password");

        _loggedInUserMock.UserId.Returns(UserId);
        _loggedInUserMock.IsLoggedIn.Returns(true);

        _driveRepositoryMock.GetByIdAsync(Request.DriveId).Returns(drive);
        _driveRepositoryMock.IsLetterUniqueAsync(Request.Letter, UserId).Returns(true);

        _nasConnectorMock.GetConnectedLetters().Returns(new HashSet<string>(["Z"]));
        _nasConnectorMock.IsMountedFrom(Arg.Is<Drive>(d => d.Letter == "Z" && d.Name == Request.Name)).Returns(true);

        Result result = await _updateDrive.Handle(Request);

        result.IsSuccess.Should().BeTrue();
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_UnmountTheOldShare_WhenTheShareChangesAtTheSameLetter()
    {
        Drive drive = Drive.Create(UserId, "Z", "192.168.0.1", "Photos", "Username", "Password");

        _loggedInUserMock.UserId.Returns(UserId);
        _loggedInUserMock.IsLoggedIn.Returns(true);

        _driveRepositoryMock.GetByIdAsync(Request.DriveId).Returns(drive);

        _nasConnectorMock.GetConnectedLetters().Returns(new HashSet<string>(["Z"]));
        _nasConnectorMock.IsMountedFrom(drive).Returns(true);
        _nasConnectorMock.DisconnectAsync(Arg.Any<Drive>()).Returns(Result.Success());

        Result result = await _updateDrive.Handle(Request with { Name = "Video" });

        result.IsSuccess.Should().BeTrue();
        await _nasConnectorMock.Received(1).DisconnectAsync(drive);
        drive.Name.Should().Be("Video");
    }

    [Fact]
    public async Task Handle_Should_NotUnmount_WhenOnlyTheFlagsChangeAtTheSameShare()
    {
        Drive drive = Drive.Create(UserId, "Z", "192.168.0.1", "Name", "Username", "Password");

        _loggedInUserMock.UserId.Returns(UserId);
        _loggedInUserMock.IsLoggedIn.Returns(true);

        _driveRepositoryMock.GetByIdAsync(Request.DriveId).Returns(drive);

        _nasConnectorMock.GetConnectedLetters().Returns(new HashSet<string>(["Z"]));
        _nasConnectorMock.IsMountedFrom(drive).Returns(true);

        Result result = await _updateDrive.Handle(Request with { AutoConnect = false });

        result.IsSuccess.Should().BeTrue();
        await _nasConnectorMock.DidNotReceive().DisconnectAsync(Arg.Any<Drive>());
    }

    private Drive MountedPersistent(int? openHandles)
    {
        Drive drive = Drive.Create(UserId, "Z", "192.168.0.1", "Name", "Username", "Password", persistent: true);

        _loggedInUserMock.UserId.Returns(UserId);
        _loggedInUserMock.IsLoggedIn.Returns(true);

        _driveRepositoryMock.GetByIdAsync(Request.DriveId).Returns(drive);

        _nasConnectorMock.IsMountedFrom(drive).Returns(true);
        _nasConnectorMock.IsLiveFrom(drive).Returns(true);
        _nasConnectorMock.CountOpenHandles("Z").Returns(openHandles);
        _nasConnectorMock.DisconnectAsync(Arg.Any<Drive>()).Returns(Result.Success());
        _nasConnectorMock.ConnectAsync(Arg.Any<Drive>()).Returns(Result.Success());

        return drive;
    }

    [Fact]
    public async Task Handle_Should_RemountUnderTheNewFlag_WhenPersistenceChangesOnAnIdleMount()
    {
        Drive drive = MountedPersistent(openHandles: 0);

        Result result = await _updateDrive.Handle(Request with { Persistent = false });

        result.IsSuccess.Should().BeTrue();
        drive.Persistent.Should().BeFalse();
        Received.InOrder(() =>
        {
            _nasConnectorMock.DisconnectAsync(drive);
            _nasConnectorMock.ConnectAsync(drive);
        });
    }

    [Fact]
    public async Task Handle_Should_ReportTheEditAsSaved_WhenOnlyTheRemountFails()
    {
        Drive drive = MountedPersistent(openHandles: 0);
        _nasConnectorMock.ConnectAsync(Arg.Any<Drive>()).Returns(Result.Failure(DriveErrors.HostUnreachable("192.168.0.1")));

        Result<DriveUpdate> result = await _updateDrive.Handle(Request with { Persistent = false });

        result.IsSuccess.Should().BeTrue();
        result.Value.RemountError.Should().NotBeNull();
        drive.Persistent.Should().BeFalse();
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_NotReportATimeout_WhenTheRemountSettledLate()
    {
        MountedPersistent(openHandles: 0);
        _nasConnectorMock.ConnectAsync(Arg.Any<Drive>()).Returns(Result.Failure(DriveErrors.ConnectionTimedOut));

        Result<DriveUpdate> result = await _updateDrive.Handle(Request with { Persistent = false });

        result.Value.RemountError.Should().BeNull();
    }

    [Theory]
    [InlineData(2)]
    [InlineData(null)]
    public async Task Handle_Should_LeaveTheMountAlone_WhenPersistenceChangesWhileFilesMayBeOpen(int? openHandles)
    {
        Drive drive = MountedPersistent(openHandles);

        Result result = await _updateDrive.Handle(Request with { Persistent = false });

        result.IsSuccess.Should().BeTrue();
        drive.Persistent.Should().BeFalse();
        await _nasConnectorMock.DidNotReceive().DisconnectAsync(Arg.Any<Drive>());
    }

    [Fact]
    public async Task Handle_Should_DropARememberedMapping_WhenPersistenceIsSwitchedOff()
    {
        Drive drive = MountedPersistent(openHandles: null);
        _nasConnectorMock.IsLiveFrom(drive).Returns(false);

        Result result = await _updateDrive.Handle(Request with { Persistent = false });

        result.IsSuccess.Should().BeTrue();
        await _nasConnectorMock.Received(1).DisconnectAsync(drive);
        await _nasConnectorMock.DidNotReceive().ConnectAsync(Arg.Any<Drive>());
    }
}
