using Helix.Application.Abstractions.NasSystems;
using Helix.Domain.Drives;
using Helix.Domain.NasSystems;

namespace Helix.Application.Core.NasSystems;

public static class NasCredentials
{
    public static NasEndpoint EndpointFor(NasSystem system, IEnumerable<Drive> drives, string? address = null) => new(
        system.Id,
        system.Vendor,
        address ?? system.Host,
        system.Port,
        system.UseHttps,
        For(system, drives),
        system.TrustedCertificateFor(address ?? system.Host, system.Port),
        system.AllowsPlainHttp);

    public static IReadOnlyList<NasCredential> For(NasSystem system, IEnumerable<Drive> drives)
    {
        List<NasCredential> candidates = [];

        if (system.HasOwnCredentials)
        {
            candidates.Add(new NasCredential(system.Username, system.Password));
        }

        IEnumerable<NasCredential> borrowed = drives
            .Where(drive => drive.IsOnSameServerAs(system.Host))
            .Where(drive => drive.Protocol.UsesCredentials())
            .Where(drive => !string.IsNullOrWhiteSpace(drive.Username) && !string.IsNullOrEmpty(drive.Password))
            .OrderByDescending(drive => drive.LastConnectedOnUtc ?? DateTime.MinValue)
            .Select(drive => new NasCredential(drive.Username, drive.Password));

        foreach (NasCredential credential in borrowed)
        {
            if (!candidates.Contains(credential))
            {
                candidates.Add(credential);
            }
        }

        return candidates;
    }

    public static IReadOnlyList<string> HostsOf(IEnumerable<Drive> drives) => [.. drives
        .Select(drive => drive.Host.Trim())
        .Where(host => host.Length > 0)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Order(StringComparer.OrdinalIgnoreCase)];
}
