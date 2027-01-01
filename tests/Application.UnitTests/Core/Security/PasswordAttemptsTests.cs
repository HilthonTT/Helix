using FluentAssertions;
using Helix.Application.Core.Security;

namespace Application.UnitTests.Core.Security;

public class PasswordAttemptsTests
{
    private readonly string _username = Guid.NewGuid().ToString("N");

    [Fact]
    public void Failed_Should_SlowDownAfterThreeTries_AndStopAtThirtySeconds()
    {
        double[] delays = [.. Enumerable.Range(0, 9).Select(_ => PasswordAttempts.Failed(_username).TotalSeconds)];

        delays.Should().Equal(0, 0, 0, 2, 4, 8, 16, 30, 30);
    }

    [Fact]
    public void Failed_Should_CountOneAccount_HoweverItsNameIsTyped()
    {
        PasswordAttempts.Failed(_username);
        PasswordAttempts.Failed(_username.ToUpperInvariant());
        PasswordAttempts.Failed($" {_username} ");

        PasswordAttempts.Failed(_username).Should().Be(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void Succeeded_Should_ForgiveOnlyTheAccountThatSignedIn()
    {
        string other = Guid.NewGuid().ToString("N");

        for (int i = 0; i < 4; i++)
        {
            PasswordAttempts.Failed(_username);
            PasswordAttempts.Failed(other);
        }

        PasswordAttempts.Succeeded(other);

        PasswordAttempts.Failed(other).Should().Be(TimeSpan.Zero);
        PasswordAttempts.Failed(_username).Should().Be(TimeSpan.FromSeconds(4));
    }
}
