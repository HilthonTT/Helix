namespace Helix.Infrastructure.NasSystems;

internal sealed class NasCertificates
{
    private readonly Lock _gate = new();

    private readonly Dictionary<string, string?> _trusted = new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, string> _refused = new(StringComparer.OrdinalIgnoreCase);

    public void Expect(string host, int port, string? fingerprint)
    {
        lock (_gate)
        {
            if (!string.IsNullOrEmpty(fingerprint))
            {
                _trusted[Key(host, port)] = fingerprint;
            }
            else
            {
                _trusted.TryAdd(Key(host, port), null);
            }
        }
    }

    public bool Accepts(string host, int port, string fingerprint, bool issuedByAnAuthority)
    {
        string key = Key(host, port);

        lock (_gate)
        {
            if (!_trusted.TryGetValue(key, out string? trusted))
            {
                return true;
            }

            if (trusted is not null && trusted != fingerprint && !issuedByAnAuthority)
            {
                _refused[key] = fingerprint;

                return false;
            }

            _trusted[key] = fingerprint;
            _refused.Remove(key);

            return true;
        }
    }

    public string? TrustedBy(string host, int port)
    {
        lock (_gate)
        {
            return _trusted.GetValueOrDefault(Key(host, port));
        }
    }

    public string? RefusedFrom(string host, int port)
    {
        lock (_gate)
        {
            return _refused.GetValueOrDefault(Key(host, port));
        }
    }

    public void ForgetRefusal(string host, int port)
    {
        lock (_gate)
        {
            _refused.Remove(Key(host, port));
        }
    }

    private static string Key(string host, int port) => $"{host}:{port}";
}
