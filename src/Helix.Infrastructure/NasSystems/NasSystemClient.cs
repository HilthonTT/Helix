using Helix.Application.Abstractions.NasSystems;
using Helix.Domain.NasSystems;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;

namespace Helix.Infrastructure.NasSystems;

internal sealed class NasSystemClient : INasSystemClient
{
    public static readonly TimeSpan NotANasLifetime = TimeSpan.FromMinutes(30);

    private readonly Dictionary<NasVendor, INasVendorClient> _clients;

    private readonly ConcurrentDictionary<string, DateTime> _notANas = new(StringComparer.OrdinalIgnoreCase);

    public NasSystemClient(HttpClient http, ILoggerFactory loggerFactory)
        : this(new Dictionary<NasVendor, INasVendorClient>
        {
            [NasVendor.Qnap] = new QnapClient(http, loggerFactory.CreateLogger<QnapClient>()),
            [NasVendor.Ugreen] = new UgreenClient(http, loggerFactory.CreateLogger<UgreenClient>()),
            [NasVendor.Synology] = new SynologyClient(http, loggerFactory.CreateLogger<SynologyClient>()),
        })
    {
    }

    internal NasSystemClient(Dictionary<NasVendor, INasVendorClient> clients)
    {
        _clients = clients;
    }

    public async Task<NasDetection?> DetectAsync(string host, bool force, CancellationToken cancellationToken = default)
    {
        string key = host.Trim();

        if (!force && _notANas.TryGetValue(key, out DateTime until) && until > DateTime.UtcNow)
        {
            return null;
        }

        NasProbe[] probes = await Task.WhenAll(
            _clients.OrderBy(pair => pair.Key).Select(pair => pair.Value.ProbeAsync(key, cancellationToken)));

        NasDetection? detection = probes.Select(probe => probe.Detection).FirstOrDefault(found => found is not null);

        if (detection is not null)
        {
            _notANas.TryRemove(key, out _);
        }
        else if (probes.Any(probe => probe.Answered))
        {
            _notANas[key] = DateTime.UtcNow + NotANasLifetime;
        }

        return detection;
    }

    public Task<Result<NasSystemStatus>> GetStatusAsync(NasEndpoint endpoint, CancellationToken cancellationToken = default) =>
        _clients.TryGetValue(endpoint.Vendor, out INasVendorClient? client)
            ? client.GetStatusAsync(endpoint, cancellationToken)
            : Task.FromResult(Result.Failure<NasSystemStatus>(NasSystemErrors.UnknownVendor));

    public Task<Result> PowerAsync(NasEndpoint endpoint, NasPowerAction action, CancellationToken cancellationToken = default) =>
        _clients.TryGetValue(endpoint.Vendor, out INasVendorClient? client)
            ? client.PowerAsync(endpoint, action, cancellationToken)
            : Task.FromResult(Result.Failure(NasSystemErrors.UnknownVendor));

    public void Forget(Guid nasSystemId)
    {
        foreach (INasVendorClient client in _clients.Values)
        {
            client.Forget(nasSystemId);
        }
    }
}
