using FluentAssertions;
using Helix.Application.Abstractions.NasSystems;
using Helix.Domain.NasSystems;
using Helix.Infrastructure.NasSystems;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Infrastructure.UnitTests.NasSystems;

public sealed class NasCertificateTests
{
    [Fact]
    public void Accepts_Should_TrustTheFirstCertificate_AndRefuseAnother()
    {
        var certificates = new NasCertificates();
        certificates.Expect("nas", 443, null);

        certificates.Accepts("nas", 443, "AA", issuedByAnAuthority: false).Should().BeTrue();
        certificates.Accepts("nas", 443, "BB", issuedByAnAuthority: false).Should().BeFalse();

        certificates.TrustedBy("NAS", 443).Should().Be("AA");
        certificates.RefusedFrom("nas", 443).Should().Be("BB");
    }

    [Fact]
    public void Accepts_Should_FollowARenewal_FromAnAuthority_ButNotASelfSignedOneAfterIt()
    {
        var certificates = new NasCertificates();
        certificates.Expect("nas", 443, "AA");

        certificates.Accepts("nas", 443, "BB", issuedByAnAuthority: true).Should().BeTrue();
        certificates.Accepts("nas", 443, "CC", issuedByAnAuthority: false).Should().BeFalse();
    }

    [Fact]
    public void Accepts_Should_RememberNothing_ForAServerThatIsOnlyBeingProbed()
    {
        var certificates = new NasCertificates();

        certificates.Accepts("nas", 443, "AA", issuedByAnAuthority: false).Should().BeTrue();

        certificates.TrustedBy("nas", 443).Should().BeNull();
    }

    [Fact]
    public async Task GetStatus_Should_SendNothing_WhenTheCertificateIsNotTheTrustedOne()
    {
        using X509Certificate2 certificate = SelfSigned();
        await using var server = new TlsServer(certificate);

        NasSystemClient client = Client();

        Result<NasSystemStatus> refused = await client.GetStatusAsync(Endpoint(server.Port, "0000"));

        refused.Error.Code.Should().Be("NasApi.CertificateChanged");
        refused.Error.Arguments.Should().Equal(certificate.GetCertHashString(HashAlgorithmName.SHA256));
        server.Requests.Should().Be(0);
    }

    [Fact]
    public async Task GetStatus_Should_ReachTheNas_AndReportItsCertificate_OnFirstUseAndWhenTrusted()
    {
        using X509Certificate2 certificate = SelfSigned();
        await using var server = new TlsServer(certificate);

        string fingerprint = certificate.GetCertHashString(HashAlgorithmName.SHA256);
        NasSystemClient client = Client();

        await client.GetStatusAsync(Endpoint(server.Port, null));

        int first = server.Requests;
        first.Should().BePositive();
        client.CertificateOf(Endpoint(server.Port, null)).Should().Be(fingerprint);

        await client.GetStatusAsync(Endpoint(server.Port, fingerprint));

        server.Requests.Should().BeGreaterThan(first);
    }

    [Fact]
    public void CreateClient_Should_CapHowMuchAServerCanSend()
    {
        using HttpClient client = NasHttp.CreateClient(new NasCertificates());

        client.MaxResponseContentBufferSize.Should().Be(NasHttp.MaxReplyBytes);
    }

    private static NasSystemClient Client()
    {
        var certificates = new NasCertificates();

        return new NasSystemClient(NasHttp.CreateClient(certificates), certificates, NullLoggerFactory.Instance);
    }

    private static NasEndpoint Endpoint(int port, string? trusted) => new(
        Guid.NewGuid(),
        NasVendor.Synology,
        "127.0.0.1",
        port,
        true,
        [new NasCredential("admin", "secret")],
        trusted);

    private static X509Certificate2 SelfSigned()
    {
        using RSA key = RSA.Create(2048);

        var request = new CertificateRequest("CN=nas", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        using X509Certificate2 ephemeral = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddDays(1));

        return X509CertificateLoader.LoadPkcs12(ephemeral.Export(X509ContentType.Pfx), null);
    }

    private sealed class TlsServer : IAsyncDisposable
    {
        private static readonly byte[] Reply = Encoding.ASCII.GetBytes(
            "HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\n{}");

        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly X509Certificate2 _certificate;
        private readonly Task _serving;

        private int _requests;

        public TlsServer(X509Certificate2 certificate)
        {
            _certificate = certificate;
            _listener.Start();
            _serving = ServeAsync();
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        public int Requests => Volatile.Read(ref _requests);

        public async ValueTask DisposeAsync()
        {
            _listener.Stop();

            await _serving;
        }

        private async Task ServeAsync()
        {
            while (true)
            {
                try
                {
                    using TcpClient client = await _listener.AcceptTcpClientAsync();
                    await using var secure = new SslStream(client.GetStream());

                    await secure.AuthenticateAsServerAsync(_certificate);

                    byte[] buffer = new byte[4096];
                    if (await secure.ReadAsync(buffer) == 0)
                    {
                        continue;
                    }

                    Interlocked.Increment(ref _requests);

                    await secure.WriteAsync(Reply);
                }
                catch (Exception ex) when (ex is IOException or System.Security.Authentication.AuthenticationException)
                {
                }
                catch (Exception ex) when (ex is SocketException or ObjectDisposedException or InvalidOperationException)
                {
                    return;
                }
            }
        }
    }
}
