using FluentAssertions;
using Helix.Application.Core.CommandLine;

namespace Application.UnitTests.Core.CommandLine;

public sealed class CommandRequestTests
{
    [Theory]
    [InlineData(CommandVerb.Connect, "Z", false)]
    [InlineData(CommandVerb.DisconnectGroup, "Home office", true)]
    [InlineData(CommandVerb.ConnectAll, "", false)]
    public void Decode_Should_ReturnWhatWasEncoded(CommandVerb verb, string target, bool fromLink)
    {
        var request = new CommandRequest(verb, target, fromLink, Guid.NewGuid());

        CommandRequest.Decode(request.Encode()).Should().Be(request);
    }

    [Fact]
    public void Decode_Should_AcceptARequestWithoutAUser()
    {
        string payload = string.Join(CommandRequest.Separator, "Connect", "Z", string.Empty);

        CommandRequest.Decode(payload).Should().Be(new CommandRequest(CommandVerb.Connect, "Z"));
    }

    [Fact]
    public void Decode_Should_NotThrow_When_ThePayloadIsEmpty()
    {
        CommandRequest.Decode(string.Empty).Verb.Should().Be(CommandVerb.Unknown);
    }

    [Theory]
    [InlineData("helix://disconnect-all", CommandVerb.DisconnectAll, "", true)]
    [InlineData("helix://connect/Z", CommandVerb.Connect, "Z", false)]
    public void FromUri_Should_AskOnlyBeforeDisconnecting(string link, CommandVerb verb, string target, bool asks)
    {
        CommandRequest request = CommandRequest.FromUri(link);

        request.Should().Be(new CommandRequest(verb, target, FromLink: true));
        request.NeedsConfirmation.Should().Be(asks);
    }
}
