using FluentAssertions;
using Helix.Application.Abstractions.NasSystems;
using Helix.Domain.NasSystems;
using Helix.Infrastructure.NasSystems;

namespace Infrastructure.UnitTests.NasSystems;

public class NasSessionsTests
{
    private static readonly NasCredential First = new("first", "a");
    private static readonly NasCredential Second = new("second", "b");

    private static readonly NasEndpoint Endpoint =
        new(Guid.NewGuid(), NasVendor.Synology, "192.0.2.30", 5001, true, [First, Second]);

    private DateTime _now = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);

    private readonly List<NasCredential> _attempts = [];

    private NasSessions Sessions() => new(() => _now);

    private Task<Result<NasSession>> SignInAsync(NasSessions sessions, Error error) =>
        sessions.SessionAsync(
            Endpoint,
            (credential, _) =>
            {
                _attempts.Add(credential);
                return Task.FromResult(Result.Failure<string>(error));
            },
            CancellationToken.None);

    [Fact]
    public async Task AddressBlocked_Should_StopTheLoop_InsteadOfTryingTheNextAccount()
    {
        NasSessions sessions = Sessions();

        Result<NasSession> result = await SignInAsync(sessions, NasApiErrors.AddressBlocked);

        result.Error.Should().Be(NasApiErrors.AddressBlocked);
        _attempts.Should().Equal(First);
        sessions.HasUntriedCredential(Endpoint).Should().BeFalse();
    }

    [Fact]
    public async Task AddressBlocked_Should_KeepEverySignInAway_ForHalfAnHour()
    {
        NasSessions sessions = Sessions();

        await SignInAsync(sessions, NasApiErrors.AddressBlocked);

        _now += TimeSpan.FromMinutes(2);
        (await SignInAsync(sessions, NasApiErrors.AddressBlocked)).Error.Should().Be(NasApiErrors.AddressBlocked);
        _attempts.Should().ContainSingle();

        _now += NasSessions.RejectionLifetime;
        await SignInAsync(sessions, NasApiErrors.AddressBlocked);
        _attempts.Should().HaveCount(2);
    }

    [Fact]
    public async Task Forget_Should_ClearTheBlock()
    {
        NasSessions sessions = Sessions();

        await SignInAsync(sessions, NasApiErrors.AddressBlocked);
        sessions.Forget(Endpoint.Id);
        await SignInAsync(sessions, NasApiErrors.AddressBlocked);

        _attempts.Should().HaveCount(2);
    }

    [Fact]
    public async Task ARejectedPassword_Should_StillMoveOnToTheNextAccount()
    {
        NasSessions sessions = Sessions();

        await SignInAsync(sessions, NasApiErrors.SignInRejected);

        _attempts.Should().Equal(First, Second);
    }
}
