using Helix.Application.Abstractions.Connector;
using Helix.Domain.Drives;
using Microsoft.Extensions.Logging;
using System.Net.Sockets;

namespace Helix.Infrastructure.Connector;

internal sealed class HostDiagnostics(ILogger<HostDiagnostics> logger) : IHostDiagnostics
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(3);

    public async Task<HostProbe> ProbeAsync(
        string host,
        CancellationToken cancellationToken = default,
        IReadOnlyList<int>? ports = null)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return new HostProbe(false, null, null);
        }

        string trimmed = host.Trim();
        string? alternate = await Task.Run(() => HostSpelling.AlternateOf(trimmed), cancellationToken);

        bool couldNotTell = false;

        foreach (int port in ports ?? DriveProtocols.SmbPorts)
        {
            switch (await CanConnectAsync(trimmed, port, cancellationToken))
            {
                case true:
                    return new HostProbe(true, port, alternate);

                case null:
                    couldNotTell = true;
                    break;
            }
        }

        return new HostProbe(couldNotTell, null, alternate);
    }

    private async Task<bool?> CanConnectAsync(string host, int port, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ProbeTimeout);

        using var client = new TcpClient();

        try
        {
            await client.ConnectAsync(host, port, timeout.Token);

            return true;
        }
        catch (SocketException ex) when (ex.SocketErrorCode is SocketError.AccessDenied or SocketError.TryAgain or SocketError.NoRecovery)
        {
            logger.LogDebug("The probe on port {Port} could not be made: {Reason}.", port, ex.SocketErrorCode);

            return null;
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException)
        {
            return false;
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Could not probe a host on port {Port} while diagnosing a drive.", port);

            return null;
        }
    }
}
