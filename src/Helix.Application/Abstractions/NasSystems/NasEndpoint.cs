using Helix.Domain.NasSystems;

namespace Helix.Application.Abstractions.NasSystems;

public sealed record NasEndpoint(
    Guid Id,
    NasVendor Vendor,
    string Host,
    int Port,
    bool UseHttps,
    IReadOnlyList<NasCredential> Credentials,
    string? TrustedCertificate = null,
    bool AllowsPlainHttp = false)
{
    public string Address => $"{Vendor}|{Host.ToUpperInvariant()}|{Port}|{UseHttps}";

    public override string ToString() => $"{nameof(NasEndpoint)} {{ Id = {Id}, Vendor = {Vendor} }}";
}
