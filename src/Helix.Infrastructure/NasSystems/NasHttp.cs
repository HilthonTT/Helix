using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using Helix.Application.Abstractions.NasSystems;
using Helix.Domain.NasSystems;

namespace Helix.Infrastructure.NasSystems;

internal static class NasHttp
{
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(12);

    public static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(3);

    public const int MaxReplyBytes = 16 * 1024 * 1024;

    public static HttpClient CreateClient(NasCertificates certificates)
    {
        var handler = new SocketsHttpHandler
        {
            UseCookies = false,
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All,
            UseProxy = false,
            ConnectTimeout = TimeSpan.FromSeconds(5),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectCallback = (context, cancellationToken) => ConnectAsync(context, certificates, cancellationToken),
        };

        var client = new HttpClient(handler)
        {
            Timeout = Timeout.InfiniteTimeSpan,
            MaxResponseContentBufferSize = MaxReplyBytes,
        };

        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Helix", "1.0"));

        return client;
    }

    public static Uri BaseUri(string host, int port, bool useHttps) => new UriBuilder
    {
        Scheme = useHttps ? Uri.UriSchemeHttps : Uri.UriSchemeHttp,
        Host = host,
        Port = port,
        Path = "/",
    }.Uri;

    private static async ValueTask<Stream> ConnectAsync(
        SocketsHttpConnectionContext context,
        NasCertificates certificates,
        CancellationToken cancellationToken)
    {
        string host = context.DnsEndPoint.Host;
        int port = context.DnsEndPoint.Port;

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };

        try
        {
            await socket.ConnectAsync(context.DnsEndPoint, cancellationToken);
        }
        catch
        {
            socket.Dispose();
            certificates.ForgetRefusal(host, port);

            throw;
        }

        var stream = new NetworkStream(socket, ownsSocket: true);

        if (context.InitialRequestMessage.RequestUri?.Scheme != Uri.UriSchemeHttps)
        {
            return stream;
        }

        var secure = new SslStream(stream);

        try
        {
            await secure.AuthenticateAsClientAsync(
                new SslClientAuthenticationOptions
                {
                    TargetHost = host,
                    RemoteCertificateValidationCallback = (_, certificate, _, errors) =>
                        certificate is not null &&
                        certificates.Accepts(
                            host,
                            port,
                            certificate.GetCertHashString(HashAlgorithmName.SHA256),
                            issuedByAnAuthority: errors == SslPolicyErrors.None),
                },
                cancellationToken);

            return secure;
        }
        catch
        {
            await secure.DisposeAsync();

            throw;
        }
    }

    public static async Task<NasProbe> ProbeAsync(
        HttpClient http,
        string host,
        NasVendor vendor,
        IReadOnlyList<(bool UseHttps, int Port)> candidates,
        Func<Uri, HttpRequestMessage> request,
        Func<HttpResponseMessage, string, bool> accept,
        CancellationToken cancellationToken)
    {
        bool?[] answers = await Task.WhenAll(candidates.Select(candidate =>
            AnswersAsync(http, request(BaseUri(host, candidate.Port, candidate.UseHttps)), accept, cancellationToken)));

        for (int i = 0; i < candidates.Count; i++)
        {
            if (answers[i] == true)
            {
                return new NasProbe(new NasDetection(vendor, candidates[i].Port, candidates[i].UseHttps), Answered: true);
            }
        }

        return new NasProbe(null, Answered: answers.Any(answer => answer is not null));
    }

    private static async Task<bool?> AnswersAsync(
        HttpClient http,
        HttpRequestMessage request,
        Func<HttpResponseMessage, string, bool> accept,
        CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ProbeTimeout);

        try
        {
            using HttpRequestMessage owned = request;
            owned.Headers.ConnectionClose = true;

            using HttpResponseMessage response = await http.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            string body = await response.Content.ReadAsStringAsync(timeout.Token);

            return accept(response, body);
        }
        catch (InvalidOperationException)
        {
            return false;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }
}
