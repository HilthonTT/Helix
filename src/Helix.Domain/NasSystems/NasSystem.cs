namespace Helix.Domain.NasSystems;

public sealed class NasSystem : Entity, IAuditable
{
    public const int MaximumNameLength = 100;

    public const int MaximumHostLength = 253;

    private const char CertificateSeparator = ';';

    private NasSystem(
        Guid id,
        Guid userId,
        NasVendor vendor,
        string host,
        int port,
        bool useHttps)
        : base(id)
    {
        Ensure.NotNullOrEmpty(id, nameof(id));
        Ensure.NotNullOrEmpty(userId, nameof(userId));
        Ensure.NotNullOrEmpty(host, nameof(host));
        Ensure.MustBePositive(port, nameof(port));

        UserId = userId;
        Vendor = vendor;
        Host = host.Trim();
        Name = Host.Length > MaximumNameLength ? Host[..MaximumNameLength] : Host;
        Port = port;
        UseHttps = useHttps;
        Username = string.Empty;
        Password = string.Empty;
        TrustedCertificates = string.Empty;

        DateTime utcNow = DateTime.UtcNow;

        CreatedOnUtc = utcNow;
        ModifiedOnUtc = utcNow;
    }

    private NasSystem()
    {
        Name = null!;
        Host = null!;
        Username = null!;
        Password = null!;
        TrustedCertificates = null!;
    }

    public Guid UserId { get; private set; }

    public string Name { get; private set; }

    public NasVendor Vendor { get; private set; }

    public string Host { get; private set; }

    public int Port { get; private set; }

    public bool UseHttps { get; private set; }

    public bool AllowsPlainHttp { get; private set; }

    public string Username { get; private set; }

    public string Password { get; private set; }

    public string TrustedCertificates { get; private set; }

    public DateTime CreatedOnUtc { get; set; }

    public DateTime? ModifiedOnUtc { get; set; }

    public bool HasOwnCredentials => Username.Length > 0 && Password.Length > 0;

    public static NasSystem Detected(Guid userId, NasVendor vendor, string host, int port, bool useHttps) =>
        new(Guid.CreateVersion7(), userId, vendor, host, port, useHttps);

    public bool Serves(string host) => string.Equals(Host, host.Trim(), StringComparison.OrdinalIgnoreCase);

    public void Reach(int port, bool useHttps, bool allowPlainHttp = false)
    {
        Ensure.MustBePositive(port, nameof(port));

        Port = port;
        UseHttps = useHttps;
        AllowsPlainHttp = !useHttps && allowPlainHttp;
    }

    public string? TrustedCertificateFor(string host, int port)
    {
        string prefix = CertificateKey(host, port);

        return CertificateEntries()
            .FirstOrDefault(entry => entry.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))?[prefix.Length..];
    }

    public void TrustCertificate(string host, int port, string fingerprint)
    {
        Ensure.NotNullOrEmpty(host, nameof(host));
        Ensure.NotNullOrEmpty(fingerprint, nameof(fingerprint));

        string prefix = CertificateKey(host, port);

        TrustedCertificates = string.Join(
            CertificateSeparator,
            CertificateEntries()
                .Where(entry => !entry.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .Append(prefix + fingerprint));
    }

    private string[] CertificateEntries() =>
        TrustedCertificates.Split(CertificateSeparator, StringSplitOptions.RemoveEmptyEntries);

    private static string CertificateKey(string host, int port) => $"{host.Trim()}:{port}=";

    public void UseCredentials(string username, string password)
    {
        Ensure.NotNullOrEmpty(username, nameof(username));
        Ensure.NotNullOrEmpty(password, nameof(password));

        Username = username.Trim();
        Password = password;
    }

    public void UseDriveCredentials()
    {
        Username = string.Empty;
        Password = string.Empty;
    }
}
