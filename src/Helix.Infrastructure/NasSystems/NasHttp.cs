using System.Net;
using System.Net.Http.Headers;
using Helix.Application.Abstractions.NasSystems;
using Helix.Domain.NasSystems;

namespace Helix.Infrastructure.NasSystems;

internal static class NasHttp
{
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(12);

    public static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(3);

    public static HttpClient CreateClient()
    {
        var handler = new SocketsHttpHandler
        {
            UseCookies = false,
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All,
            ConnectTimeout = TimeSpan.FromSeconds(5),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        };

        handler.SslOptions.RemoteCertificateValidationCallback = (_, _, _, _) => true;

        var client = new HttpClient(handler)
        {
            Timeout = Timeout.InfiniteTimeSpan,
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
            using HttpResponseMessage response = await http.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            string body = await response.Content.ReadAsStringAsync(timeout.Token);

            return accept(response, body);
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
