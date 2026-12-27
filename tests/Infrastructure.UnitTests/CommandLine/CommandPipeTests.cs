using FluentAssertions;
using Helix.Application.Core.CommandLine;
using Helix.Infrastructure.CommandLine;
using System.IO.Pipes;

namespace Infrastructure.UnitTests.CommandLine;

public sealed class CommandPipeTests
{
    [Fact]
    public async Task Send_Should_DeliverTheRequest_And_ReturnTheReply()
    {
        string name = $"Helix.Tests.{Guid.NewGuid():N}";
        var request = new CommandRequest(CommandVerb.Disconnect, "Z", UserId: Guid.NewGuid());

        await using var server = new NamedPipeServerStream(
            name,
            PipeDirection.InOut,
            1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

        Task<string?> reply = Task.Run(() => CommandPipe.Send(request, name));

        await server.WaitForConnectionAsync();

        using var reader = new StreamReader(server, leaveOpen: true);
        await using var writer = new StreamWriter(server, leaveOpen: true) { AutoFlush = true };

        string? payload = await reader.ReadLineAsync();
        await writer.WriteLineAsync("+done");

        CommandRequest.Decode(payload!).Should().Be(request);
        (await reply).Should().Be("+done");
    }

    [Fact]
    public void Send_Should_ReturnNull_When_NobodyListens()
    {
        CommandPipe.Send(new CommandRequest(CommandVerb.Status), $"Helix.Tests.{Guid.NewGuid():N}").Should().BeNull();
    }
}
