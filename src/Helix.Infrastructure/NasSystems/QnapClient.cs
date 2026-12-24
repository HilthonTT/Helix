using Helix.Application.Abstractions.NasSystems;
using Helix.Domain.NasSystems;
using Microsoft.Extensions.Logging;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Helix.Infrastructure.NasSystems;

internal sealed class QnapClient(HttpClient http, ILogger<QnapClient> logger) : INasVendorClient
{
    private const string SysInfo = "management/manaRequest.cgi?subfunc=sysinfo&hd=no&multicpu=1";
    private const string Smart = "disk/qsmart.cgi?func=all_hd_data";
    private const string Volumes = "management/chartReq.cgi?chart_func=disk_usage&disk_select=all&include=all";
    private const string Bandwidth = "management/chartReq.cgi?chart_func=QSM40bandwidth";
    private const string LegacyBandwidth = "management/chartReq.cgi?chart_func=bandwidth";
    private const string FirmwareUpdate = "sys/sysRequest.cgi?subfunc=firm_update";

    private readonly NasSessions _sessions = new();

    private static readonly (bool UseHttps, int Port)[] ProbePorts = [(true, 443), (true, 8081), (false, 8080), (false, 80)];

    public Task<NasProbe> ProbeAsync(string host, CancellationToken cancellationToken) =>
        NasHttp.ProbeAsync(
            http,
            host,
            NasVendor.Qnap,
            ProbePorts,
            root => new HttpRequestMessage(HttpMethod.Get, new Uri(root, "cgi-bin/authLogin.cgi")),
            (_, body) => IsQnapReply(body),
            cancellationToken);

    public async Task<Result<NasSystemStatus>> GetStatusAsync(NasEndpoint endpoint, CancellationToken cancellationToken)
    {
        Result<XElement> sysinfo = await RequestAsync(endpoint, SysInfo, cancellationToken, required: true);

        while (sysinfo.IsFailure && sysinfo.Error == NasApiErrors.ActionRefused && _sessions.HasUntriedCredential(endpoint))
        {
            sysinfo = await RequestAsync(endpoint, SysInfo, cancellationToken, required: true);
        }

        if (sysinfo.IsFailure)
        {
            return Result.Failure<NasSystemStatus>(sysinfo.Error);
        }

        Task<XElement?> smart = OptionalAsync(endpoint, Smart, cancellationToken);
        Task<XElement?> volumes = OptionalAsync(endpoint, Volumes, cancellationToken);
        Task<XElement?> bandwidth = BandwidthAsync(endpoint, cancellationToken);
        Task<NasFirmware?> firmware = FirmwareAsync(endpoint, sysinfo.Value, cancellationToken);

        await Task.WhenAll(smart, volumes, bandwidth, firmware);

        try
        {
            return QnapParser.Parse(sysinfo.Value, smart.Result, volumes.Result, bandwidth.Result, firmware.Result);
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException or OverflowException)
        {
            logger.LogWarning(ex, "A QNAP status reply could not be read.");

            return Result.Failure<NasSystemStatus>(NasApiErrors.UnexpectedResponse);
        }
    }

    public async Task<Result> PowerAsync(NasEndpoint endpoint, NasPowerAction action, CancellationToken cancellationToken)
    {
        string apply = action == NasPowerAction.Restart ? "restart" : "shutdown";

        Result<XElement> result = await RequestAsync(
            endpoint,
            $"sys/sysRequest.cgi?subfunc=power_mgmt&count={Random.Shared.Next(1, int.MaxValue)}&apply={apply}",
            cancellationToken,
            tolerateEmpty: true);

        return result.IsSuccess ? Result.Success() : Result.Failure(result.Error);
    }

    public void Forget(Guid nasSystemId) => _sessions.Forget(nasSystemId);

    private async Task<XElement?> OptionalAsync(NasEndpoint endpoint, string path, CancellationToken cancellationToken)
    {
        Result<XElement> result = await RequestAsync(endpoint, path, cancellationToken);
        if (result.IsSuccess)
        {
            return result.Value;
        }

        logger.LogDebug("An optional QNAP reading was not available: {Reason}", result.Error.Code);

        return null;
    }

    private async Task<XElement?> BandwidthAsync(NasEndpoint endpoint, CancellationToken cancellationToken)
    {
        XElement? current = await OptionalAsync(endpoint, Bandwidth, cancellationToken);
        if (current?.Element("bandwidth_info") is not null)
        {
            return current;
        }

        return await OptionalAsync(endpoint, LegacyBandwidth, cancellationToken);
    }

    private async Task<NasFirmware?> FirmwareAsync(NasEndpoint endpoint, XElement sysinfo, CancellationToken cancellationToken)
    {
        string? installed = QnapParser.InstalledVersion(sysinfo);

        if (_sessions.FirmwareIsFresh(endpoint.Id, out NasFirmware? cached))
        {
            return cached is null ? null : cached with { InstalledVersion = installed };
        }

        XElement? update = await OptionalAsync(endpoint, FirmwareUpdate, cancellationToken);

        NasFirmware firmware = new(installed, update is null ? null : QnapParser.AvailableVersion(update));

        _sessions.RememberFirmware(endpoint.Id, firmware);

        return firmware;
    }

    private async Task<Result<XElement>> RequestAsync(
        NasEndpoint endpoint,
        string path,
        CancellationToken cancellationToken,
        bool tolerateEmpty = false,
        bool required = false)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            Result<NasSession> session = await _sessions.SessionAsync(
                endpoint,
                (credential, token) => LoginAsync(endpoint, credential, token),
                cancellationToken);

            if (session.IsFailure)
            {
                return Result.Failure<XElement>(session.Error);
            }

            Uri uri = new(NasHttp.BaseUri(endpoint.Host, endpoint.Port, endpoint.UseHttps), $"cgi-bin/{path}&sid={Uri.EscapeDataString(session.Value.Token)}");

            Result<string> body = await SendAsync(new HttpRequestMessage(HttpMethod.Get, uri), cancellationToken);
            if (body.IsFailure)
            {
                if (required && body.Error == NasApiErrors.ActionRefused)
                {
                    _sessions.Refuse(endpoint, session.Value);
                }

                return Result.Failure<XElement>(body.Error);
            }

            if (tolerateEmpty && string.IsNullOrWhiteSpace(body.Value))
            {
                return new XElement("QDocRoot");
            }

            XElement root;
            try
            {
                root = QnapParser.Load(body.Value);
            }
            catch (Exception ex) when (ex is XmlException or FormatException)
            {
                if (tolerateEmpty)
                {
                    return new XElement("QDocRoot");
                }

                return Result.Failure<XElement>(NasApiErrors.UnexpectedResponse);
            }

            if (!QnapParser.IsSessionExpired(root))
            {
                return root;
            }

            if (attempt == 0)
            {
                _sessions.Drop(endpoint, session.Value);
            }
            else
            {
                _sessions.Refuse(endpoint, session.Value);
            }
        }

        return Result.Failure<XElement>(NasApiErrors.ActionRefused);
    }

    private async Task<Result<string>> LoginAsync(NasEndpoint endpoint, NasCredential credential, CancellationToken cancellationToken)
    {
        string password = Convert.ToBase64String(Encoding.UTF8.GetBytes(credential.Password));
        Uri login = new(NasHttp.BaseUri(endpoint.Host, endpoint.Port, endpoint.UseHttps), "cgi-bin/authLogin.cgi");

        var post = new HttpRequestMessage(HttpMethod.Post, login)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["user"] = credential.Username,
                ["pwd"] = password,
                ["remme"] = "1",
            }),
        };

        Result<XElement> first = await LoginReplyAsync(post, cancellationToken);
        if (first.IsFailure)
        {
            return Result.Failure<string>(first.Error);
        }

        Result<string> answer = Interpret(first.Value);
        if (answer.IsSuccess || answer.Error == NasApiErrors.TwoStepVerification)
        {
            return answer;
        }

        Uri fallback = new(login, $"?user={Uri.EscapeDataString(credential.Username)}&pwd={Uri.EscapeDataString(password)}&remme=1");

        Result<XElement> second = await LoginReplyAsync(new HttpRequestMessage(HttpMethod.Get, fallback), cancellationToken);

        return second.IsFailure ? Result.Failure<string>(second.Error) : Interpret(second.Value);
    }

    private static bool IsQnapReply(string body)
    {
        try
        {
            QnapParser.Load(body);
            return true;
        }
        catch (Exception ex) when (ex is XmlException or FormatException)
        {
            return false;
        }
    }

    private static Result<string> Interpret(XElement reply)
    {
        if (QnapParser.NeedsTwoStepVerification(reply))
        {
            return Result.Failure<string>(NasApiErrors.TwoStepVerification);
        }

        return QnapParser.SessionId(reply) is string sid
            ? sid
            : Result.Failure<string>(NasApiErrors.SignInRejected);
    }

    private async Task<Result<XElement>> LoginReplyAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Result<string> body = await SendAsync(request, cancellationToken);
        if (body.IsFailure)
        {
            return Result.Failure<XElement>(body.Error);
        }

        try
        {
            return QnapParser.Load(body.Value);
        }
        catch (Exception ex) when (ex is XmlException or FormatException)
        {
            return Result.Failure<XElement>(NasApiErrors.UnexpectedResponse);
        }
    }

    private async Task<Result<string>> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(NasHttp.RequestTimeout);

        try
        {
            using (request)
            using (HttpResponseMessage response = await http.SendAsync(request, timeout.Token))
            {
                if (!response.IsSuccessStatusCode)
                {
                    logger.LogDebug("A QNAP request answered {StatusCode}.", (int)response.StatusCode);

                    return Result.Failure<string>((int)response.StatusCode is 401 or 403
                        ? NasApiErrors.ActionRefused
                        : NasApiErrors.UnexpectedResponse);
                }

                return await response.Content.ReadAsStringAsync(timeout.Token);
            }
        }
        catch (InvalidOperationException)
        {
            return Result.Failure<string>(NasApiErrors.UnexpectedResponse);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<string>(NasApiErrors.Unreachable);
        }
        catch (HttpRequestException ex)
        {
            logger.LogDebug("A QNAP request failed: {Reason}", ex.HttpRequestError);

            return Result.Failure<string>(NasApiErrors.Unreachable);
        }
    }
}
