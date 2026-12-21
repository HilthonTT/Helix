using Helix.Application.Abstractions.NasSystems;
using Helix.Domain.NasSystems;

namespace Helix.Application.Core.NasSystems;

public static class NasCertificateTrust
{
    public static string? Unrecorded(NasEndpoint endpoint, INasSystemClient client) =>
        endpoint.UseHttps && endpoint.TrustedCertificate is null && client.CertificateOf(endpoint) is { Length: > 0 } seen
            ? seen
            : null;

    public static bool Record(NasSystem system, NasEndpoint endpoint, INasSystemClient client)
    {
        if (Unrecorded(endpoint, client) is not string fingerprint)
        {
            return false;
        }

        system.TrustCertificate(endpoint.Host, endpoint.Port, fingerprint);

        return true;
    }
}
