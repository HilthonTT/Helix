using Helix.Application.Abstractions.NasSystems;
using Helix.Domain.NasSystems;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;

namespace Helix.Infrastructure.NasSystems;

internal sealed class NasSystemClient : INasSystemClient
{
    public static readonly TimeSpan NotANasLifetime = TimeSpan.FromMinutes(30);

    private readonly Dictionary<NasVendor, INasVendorClient> _clients;

    private readonly NasCertificates _certificates;

    private readonly ConcurrentDictionary<string, DateTime> _notANas = new(StringComparer.OrdinalIgnoreCase);

    public NasSystemClient(HttpClient http, NasCertificates certificates, ILoggerFactory loggerFactory)
        : this(new Dictionary<NasVendor, INasVendorClient>
        {
            [NasVendor.Qnap] = new QnapClient(http, loggerFactory.CreateLogger<QnapClient>()),
            [NasVendor.Ugreen] = new UgreenClient(http, loggerFactory.CreateLogger<UgreenClient>()),
            [NasVendor.Synology] = new SynologyClient(http, loggerFactory.CreateLogger<SynologyClient>()),
        }, certificates)
    {
    }

    internal NasSystemClient(Dictionary<NasVendor, INasVendorClient> clients, NasCertificates? certificates = null)
    {
        _clients = clients;
        _certificates = certificates ?? new NasCertificates();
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

    public async Task<Result<NasSystemStatus>> GetStatusAsync(NasEndpoint endpoint, CancellationToken cancellationToken = default)
    {
        if (!_clients.TryGetValue(endpoint.Vendor, out INasVendorClient? client))
        {
            return Result.Failure<NasSystemStatus>(NasSystemErrors.UnknownVendor);
        }

        if (!MaySignIn(endpoint))
        {
            return Result.Failure<NasSystemStatus>(NasApiErrors.NotEncrypted);
        }

        ExpectCertificate(endpoint);

        Result<NasSystemStatus> status = await client.GetStatusAsync(endpoint, cancellationToken);

        return status.IsFailure ? Result.Failure<NasSystemStatus>(Explain(endpoint, status.Error)) : status;
    }

    public async Task<Result> PowerAsync(NasEndpoint endpoint, NasPowerAction action, CancellationToken cancellationToken = default)
    {
        if (!_clients.TryGetValue(endpoint.Vendor, out INasVendorClient? client))
        {
            return Result.Failure(NasSystemErrors.UnknownVendor);
        }

        if (!MaySignIn(endpoint))
        {
            return Result.Failure(NasApiErrors.NotEncrypted);
        }

        ExpectCertificate(endpoint);

        Result result = await client.PowerAsync(endpoint, action, cancellationToken);

        return result.IsFailure ? Result.Failure(Explain(endpoint, result.Error)) : result;
    }

    public string? CertificateOf(NasEndpoint endpoint) =>
        endpoint.UseHttps ? _certificates.TrustedBy(HostOf(endpoint), endpoint.Port) : null;

    public void Forget(Guid nasSystemId)
    {
        foreach (INasVendorClient client in _clients.Values)
        {
            client.Forget(nasSystemId);
        }
    }

    private static bool MaySignIn(NasEndpoint endpoint) => endpoint.UseHttps || endpoint.AllowsPlainHttp;

    private void ExpectCertificate(NasEndpoint endpoint)
    {
        if (endpoint.UseHttps)
        {
            _certificates.Expect(HostOf(endpoint), endpoint.Port, endpoint.TrustedCertificate);
        }
    }

    private Error Explain(NasEndpoint endpoint, Error error) =>
        endpoint.UseHttps &&
        error == NasApiErrors.Unreachable &&
        _certificates.RefusedFrom(HostOf(endpoint), endpoint.Port) is string refused
            ? NasApiErrors.CertificateChanged(refused)
            : error;

    private static string HostOf(NasEndpoint endpoint) =>
        NasHttp.BaseUri(endpoint.Host, endpoint.Port, endpoint.UseHttps).IdnHost;
}
