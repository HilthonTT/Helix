using FluentAssertions;
using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Data;
using Helix.Application.Core.Drives;
using Helix.Application.Features.Drives.Commands;
using Helix.Application.Features.Drives.Contracts;
using Helix.Domain.Drives;
using Helix.Domain.NasSystems;
using Helix.Domain.Users;
using NSubstitute;

namespace Application.UnitTests.Features.Drives.Commands;

public sealed class ChangeServerCredentialsTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private readonly IDriveRepository _driveRepositoryMock = Substitute.For<IDriveRepository>();
    private readonly INasSystemRepository _nasSystemRepositoryMock = Substitute.For<INasSystemRepository>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();
    private readonly ILoggedInUser _loggedInUserMock = Substitute.For<ILoggedInUser>();
    private readonly INasConnector _nasConnectorMock = Substitute.For<INasConnector>();

    private readonly Drive _media = Drive.Create(UserId, "Z", "nas.local", "Media", "hans", "old");
    private readonly Drive _photos = Drive.Create(UserId, "Y", "NAS.local", "Photos", "Hans", "old");
    private readonly Drive _guest = Drive.Create(UserId, "X", "nas.local", "Public", "guest", "guest");
    private readonly Drive _elsewhere = Drive.Create(UserId, "W", "other.local", "Media", "hans", "old");

    public ChangeServerCredentialsTests()
    {
        _loggedInUserMock.IsLoggedIn.Returns(true);
        _loggedInUserMock.UserId.Returns(UserId);

        _driveRepositoryMock.GetByIdAsync(_media.Id, Arg.Any<CancellationToken>()).Returns(_media);
        _driveRepositoryMock.GetAsync(UserId, Arg.Any<CancellationToken>()).Returns([_media, _photos, _guest, _elsewhere]);
        _nasSystemRepositoryMock.GetAsync(UserId, Arg.Any<CancellationToken>()).Returns([]);

        _nasConnectorMock.TestAsync(Arg.Any<Drive>(), Arg.Any<CancellationToken>()).Returns(Result.Success());
    }

    private ChangeServerCredentials Handler() => new(
        _driveRepositoryMock,
        _nasSystemRepositoryMock,
        _unitOfWorkMock,
        _loggedInUserMock,
        _nasConnectorMock);

    [Fact]
    public async Task Handle_Should_ChangeEveryDriveOnTheServer_ThatSignsInAsTheSameAccount()
    {
        Result<ServerCredentialChange> result = await Handler().Handle(
            new ChangeServerCredentials.Request(_media.Id, "hans", "new"));

        result.Value.Letters.Should().Equal("Y", "Z");
        result.Value.Checked.Should().BeTrue();

        _media.Password.Should().Be("new");
        _photos.Password.Should().Be("new");
        _guest.Password.Should().Be("guest");
        _elsewhere.Password.Should().Be("old");

        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_TestWithTheDrivesHomeNetwork()
    {
        _media.PinToNetwork("gateway:aa", "Home");

        await Handler().Handle(new ChangeServerCredentials.Request(_media.Id, "hans", "new"));

        await _nasConnectorMock.Received(1).TestAsync(
            Arg.Is<Drive>(drive => drive.HomeNetworkId == "gateway:aa"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_TestTheNewPassword_BeforeSavingAnything()
    {
        _nasConnectorMock.TestAsync(Arg.Any<Drive>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(DriveErrors.FailedToConnect("The user name or password is incorrect.")));

        Result<ServerCredentialChange> result = await Handler().Handle(
            new ChangeServerCredentials.Request(_media.Id, "hans", "wrong"));

        result.IsFailure.Should().BeTrue();
        _media.Password.Should().Be("old");
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        await _nasConnectorMock.Received(1).TestAsync(
            Arg.Is<Drive>(drive => drive.Host == "nas.local" && drive.Password == "wrong"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_SaveUnchecked_WhenALiveSessionHidesTheAnswer()
    {
        _nasConnectorMock.TestAsync(Arg.Any<Drive>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(DriveErrors.SessionConflict("Multiple connections")));

        Result<ServerCredentialChange> result = await Handler().Handle(
            new ChangeServerCredentials.Request(_media.Id, "hans", "new"));

        result.Value.Checked.Should().BeFalse();
        _media.Password.Should().Be("new");
    }

    [Fact]
    public async Task Handle_Should_NotClaimTheCheck_WhenTheDriveIsLive()
    {
        _nasConnectorMock.IsLiveFrom(_media).Returns(true);

        Result<ServerCredentialChange> result = await Handler().Handle(
            new ChangeServerCredentials.Request(_media.Id, "hans", "new"));

        result.Value.Checked.Should().BeFalse();
        _media.Password.Should().Be("new");
    }

    [Fact]
    public async Task Handle_Should_NotClaimTheCheck_WhenAnotherShareOfTheServerIsMounted()
    {
        _nasConnectorMock.HasOtherMountsOn(_media).Returns(true);

        Result<ServerCredentialChange> result = await Handler().Handle(
            new ChangeServerCredentials.Request(_media.Id, "hans", "new"));

        result.Value.Checked.Should().BeFalse();
    }

    [Fact]
    public void IsOutOfReach_Should_OnlyAcceptFailuresWhereTheServerWasNotAsked()
    {
        ServerAccounts.IsOutOfReach(DriveErrors.HostUnreachable("nas.local")).Should().BeTrue();
        ServerAccounts.IsOutOfReach(DriveErrors.ConnectionTimedOut).Should().BeTrue();
        ServerAccounts.IsOutOfReach(DriveErrors.FailedToConnect(MountErrors.ServerNotResponding)).Should().BeTrue();

        ServerAccounts.IsOutOfReach(DriveErrors.FailedToConnect(MountErrors.LogonFailure)).Should().BeFalse();
        ServerAccounts.IsOutOfReach(DriveErrors.FailedToConnect(MountErrors.PasswordIncorrect)).Should().BeFalse();
        ServerAccounts.IsOutOfReach(DriveErrors.FailedToConnect(MountErrors.AccessDenied)).Should().BeFalse();
        ServerAccounts.IsOutOfReach(DriveErrors.FailedToConnect("The user name or password is incorrect.")).Should().BeFalse();
    }

    [Fact]
    public async Task Handle_Should_NotTest_WhenAskedToSkipTheCheck()
    {
        Result<ServerCredentialChange> result = await Handler().Handle(
            new ChangeServerCredentials.Request(_media.Id, "hans", "new", SkipCheck: true));

        result.Value.Checked.Should().BeFalse();
        await _nasConnectorMock.DidNotReceiveWithAnyArgs().TestAsync(default!, default);
        _photos.Password.Should().Be("new");
    }

    [Fact]
    public async Task Handle_Should_UpdateANasSystemsOwnCredentials_OnlyWhenTheyWereTheOldOnes()
    {
        var same = NasSystem.Detected(UserId, NasVendor.Qnap, "nas.local", 443, true);
        same.UseCredentials("hans", "old");

        var different = NasSystem.Detected(UserId, NasVendor.Qnap, "nas.local", 443, true);
        different.UseCredentials("admin", "secret");

        _nasSystemRepositoryMock.GetAsync(UserId, Arg.Any<CancellationToken>()).Returns([same, different]);

        Result<ServerCredentialChange> result = await Handler().Handle(
            new ChangeServerCredentials.Request(_media.Id, "hans", "new"));

        result.Value.NasSystemsUpdated.Should().Be(1);
        same.Password.Should().Be("new");
        different.Password.Should().Be("secret");
    }

    [Fact]
    public async Task Handle_Should_Refuse_AnNfsDrive()
    {
        var nfs = Drive.Create(UserId, "V", "nas.local", "/export/media", string.Empty, string.Empty, protocol: DriveProtocol.Nfs);
        _driveRepositoryMock.GetByIdAsync(nfs.Id, Arg.Any<CancellationToken>()).Returns(nfs);

        Result<ServerCredentialChange> result = await Handler().Handle(
            new ChangeServerCredentials.Request(nfs.Id, "hans", "new"));

        result.Error.Should().Be(DriveErrors.NoCredentials);
    }

    [Fact]
    public async Task Handle_Should_Refuse_SomeoneElsesDrive()
    {
        var theirs = Drive.Create(Guid.NewGuid(), "Q", "nas.local", "Media", "hans", "old");
        _driveRepositoryMock.GetByIdAsync(theirs.Id, Arg.Any<CancellationToken>()).Returns(theirs);

        Result<ServerCredentialChange> result = await Handler().Handle(
            new ChangeServerCredentials.Request(theirs.Id, "hans", "new"));

        result.Error.Should().Be(AuthenticationErrors.InvalidPermissions);
        theirs.Password.Should().Be("old");
    }
}
