using Helix.Application.Core.CommandLine;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;

namespace Helix.Infrastructure.CommandLine;

public static class CommandPipe
{
    public const string SingleInstanceMutexName = @"Local\Helix.App.SingleInstance";

    public const string Success = "+";

    public const string Failure = "-";

    private const int ConnectTimeoutMilliseconds = 3_000;

    public static string Name
    {
        get
        {
            using Process current = Process.GetCurrentProcess();

            return $"Helix.App.Command.{current.SessionId}";
        }
    }

    public static bool IsHelixRunning()
    {
        if (!Mutex.TryOpenExisting(SingleInstanceMutexName, out Mutex? mutex))
        {
            return false;
        }

        mutex.Dispose();

        return true;
    }

    public static string? Send(CommandRequest request) => Send(request, Name);

    internal static string? Send(CommandRequest request, string pipeName)
    {
        try
        {
            using var client = new NamedPipeClientStream(
                ".",
                pipeName,
                PipeDirection.InOut,
                PipeOptions.CurrentUserOnly);

            client.Connect(ConnectTimeoutMilliseconds);

            using var writer = new StreamWriter(client, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
            using var reader = new StreamReader(client, Encoding.UTF8, leaveOpen: true);

            writer.WriteLine(request.Encode());

            return reader.ReadLine();
        }
        catch (Exception)
        {
            return null;
        }
    }
}
