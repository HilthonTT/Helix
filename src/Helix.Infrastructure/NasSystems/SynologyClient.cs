using Helix.Application.Abstractions.NasSystems;
using Helix.Domain.NasSystems;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

namespace Helix.Infrastructure.NasSystems;

internal sealed class SynologyClient(HttpClient http, ILogger<SynologyClient> logger) : INasVendorClient
{
    private const string Utilization = "SYNO.Core.System.Utilization";
    private const string DsmInfo = "SYNO.DSM.Info";
    private const string CoreSystem = "SYNO.Core.System";
    private const string Storage = "SYNO.Storage.CGI.Storage";
    private const string Network = "SYNO.DSM.Network";
    private const string Ups = "SYNO.Core.ExternalDevice.UPS";
    private const string Upgrade = "SYNO.Core.Upgrade.Server";

    private const string InfoQuery = "webapi/query.cgi?api=SYNO.API.Info&version=1&method=query&query=";

    private const int AuthVersion = 6;

    private readonly NasSessions _sessions = new();

    private readonly ConcurrentDictionary<Guid, (string Address, Dictionary<string, SynologyParser.Api> Apis)> _apis = new();

    private static readonly (bool UseHttps, int Port)[] ProbePorts =
        [(true, NasVendors.SynologyHttpsPort), (false, NasVendors.SynologyHttpPort)];

    public Task<NasProbe> ProbeAsync(string host, CancellationToken cancellationToken) =>
        NasHttp.ProbeAsync(
            http,
            host,
            NasVendor.Synology,
            ProbePorts,
            root => new HttpRequestMessage(HttpMethod.Get, new Uri(root, InfoQuery + SynologyParser.AuthApi)),
            (_, body) => SynologyParser.IsInfoReply(body),
            cancellationToken);

    public async Task<Result<NasSystemStatus>> GetStatusAsync(NasEndpoint endpoint, CancellationToken cancellationToken)
    {
        Result<JsonElement> utilization = await RequiredAsync(endpoint, cancellationToken);

        while (utilization.IsFailure && utilization.Error == NasApiErrors.ActionRefused && _sessions.HasUntriedCredential(endpoint))
        {
            utilization = await RequiredAsync(endpoint, cancellationToken);
        }

        if (utilization.IsFailure)
        {
            return Result.Failure<NasSystemStatus>(utilization.Error == NasApiErrors.NotSupported
                ? NasApiErrors.UnexpectedResponse
                : utilization.Error);
        }

        Task<JsonElement?> dsmInfo = OptionalAsync(endpoint, DsmInfo, "getinfo", 2, cancellationToken);
        Task<JsonElement?> systemInfo = OptionalAsync(endpoint, CoreSystem, "info", 3, cancellationToken);
        Task<JsonElement?> storage = OptionalAsync(
            endpoint,
            Storage,
            "load_info",
            1,
            cancellationToken,
            new Dictionary<string, string> { ["action"] = "load_info" });
        Task<JsonElement?> network = OptionalAsync(endpoint, Network, "list", 2, cancellationToken);
        Task<JsonElement?> ups = OptionalAsync(endpoint, Ups, "get", 1, cancellationToken);
        Task<NasFirmware?> firmware = FirmwareAsync(endpoint, cancellationToken);

        await Task.WhenAll(dsmInfo, systemInfo, storage, network, ups, firmware);

        try
        {
            return SynologyParser.Parse(
                utilization.Value,
                dsmInfo.Result,
                systemInfo.Result,
                storage.Result,
                network.Result,
                ups.Result,
                firmware.Result);
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException or OverflowException)
        {
            logger.LogWarning(ex, "A Synology status reply could not be read.");

            return Result.Failure<NasSystemStatus>(NasApiErrors.UnexpectedResponse);
        }
    }

    public async Task<Result> PowerAsync(NasEndpoint endpoint, NasPowerAction action, CancellationToken cancellationToken)
    {
        Result<JsonElement> result = await RequestAsync(
            endpoint,
            CoreSystem,
            action == NasPowerAction.Restart ? "reboot" : "shutdown",
            1,
            cancellationToken,
            requireData: false,
            exactVersion: true);

        return result.IsSuccess ? Result.Success() : Result.Failure(result.Error);
    }

    public void Forget(Guid nasSystemId)
    {
        _sessions.Forget(nasSystemId);
        _apis.TryRemove(nasSystemId, out _);
    }

    private Task<Result<JsonElement>> RequiredAsync(NasEndpoint endpoint, CancellationToken cancellationToken) =>
        RequestAsync(endpoint, Utilization, "get", 1, cancellationToken, required: true);

    private async Task<JsonElement?> OptionalAsync(
        NasEndpoint endpoint,
        string api,
        string method,
        int cap,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<string, string>? extra = null)
    {
        Result<JsonElement> result = await RequestAsync(endpoint, api, method, cap, cancellationToken, extra);
        if (result.IsSuccess)
        {
            return result.Value;
        }

        logger.LogDebug("An optional Synology reading was not available: {Reason}", result.Error.Code);

        return null;
    }

    private async Task<NasFirmware?> FirmwareAsync(NasEndpoint endpoint, CancellationToken cancellationToken)
    {
        if (_sessions.FirmwareIsFresh(endpoint.Id, out NasFirmware? cached))
        {
            return cached;
        }

        JsonElement? data = await OptionalAsync(endpoint, Upgrade, "check", 2, cancellationToken);

        NasFirmware? firmware = data is JsonElement value ? SynologyParser.Firmware(value) : null;

        _sessions.RememberFirmware(endpoint.Id, firmware);

        return firmware;
    }

    private async Task<Result<JsonElement>> RequestAsync(
        NasEndpoint endpoint,
        string api,
        string method,
        int cap,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<string, string>? extra = null,
        bool requireData = true,
        bool exactVersion = false,
        bool required = false)
    {
        Result<Dictionary<string, SynologyParser.Api>> apis = await ApisAsync(endpoint, cancellationToken);
        if (apis.IsFailure)
        {
            return Result.Failure<JsonElement>(apis.Error);
        }

        if (!apis.Value.TryGetValue(api, out SynologyParser.Api? info) ||
            SynologyParser.Version(info, cap, exactVersion) is not int version)
        {
            return Result.Failure<JsonElement>(NasApiErrors.NotSupported);
        }

        for (int attempt = 0; attempt < 2; attempt++)
        {
            Result<NasSession> session = await _sessions.SessionAsync(
                endpoint,
                (credential, token) => LoginAsync(endpoint, apis.Value, credential, token),
                cancellationToken);

            if (session.IsFailure)
            {
                return Result.Failure<JsonElement>(session.Error);
            }

            Dictionary<string, string> parameters = new()
            {
                ["api"] = api,
                ["version"] = version.ToString(CultureInfo.InvariantCulture),
                ["method"] = method,
            };

            foreach ((string key, string value) in extra ?? new Dictionary<string, string>())
            {
                parameters[key] = value;
            }

            parameters["_sid"] = session.Value.Token;

            Uri uri = new(Base(endpoint), $"webapi/{info.Path}?{Query(parameters)}");

            Result<JsonElement> reply = await SendAsync(new HttpRequestMessage(HttpMethod.Get, uri), cancellationToken);
            if (reply.IsFailure)
            {
                if (required && reply.Error == NasApiErrors.ActionRefused)
                {
                    _sessions.Refuse(endpoint, session.Value);
                }

                return reply;
            }

            if (SynologyParser.Succeeded(reply.Value))
            {
                if (!requireData)
                {
                    return reply.Value;
                }

                return SynologyParser.At(reply.Value, "data") is { ValueKind: JsonValueKind.Object or JsonValueKind.Array } data
                    ? data
                    : Result.Failure<JsonElement>(NasApiErrors.UnexpectedResponse);
            }

            int? code = SynologyParser.ErrorCode(reply.Value);

            if (SynologyParser.IsSessionExpired(code))
            {
                if (attempt == 0)
                {
                    _sessions.Drop(endpoint, session.Value);
                }
                else
                {
                    _sessions.Refuse(endpoint, session.Value);
                }

                continue;
            }

            logger.LogDebug("A Synology request failed: {Code}", code);

            Error error = SynologyParser.RequestError(code);

            if (required && error == NasApiErrors.ActionRefused)
            {
                _sessions.Refuse(endpoint, session.Value);
            }

            return Result.Failure<JsonElement>(error);
        }

        return Result.Failure<JsonElement>(NasApiErrors.ActionRefused);
    }

    private async Task<Result<Dictionary<string, SynologyParser.Api>>> ApisAsync(NasEndpoint endpoint, CancellationToken cancellationToken)
    {
        if (_apis.TryGetValue(endpoint.Id, out var cached) && cached.Address == endpoint.Address)
        {
            return cached.Apis;
        }

        Result<JsonElement> reply = await SendAsync(
            new HttpRequestMessage(HttpMethod.Get, new Uri(Base(endpoint), InfoQuery + "all")),
            cancellationToken);

        if (reply.IsFailure)
        {
            return Result.Failure<Dictionary<string, SynologyParser.Api>>(reply.Error == NasApiErrors.ActionRefused
                ? NasApiErrors.UnexpectedResponse
                : reply.Error);
        }

        if (!SynologyParser.Succeeded(reply.Value) ||
            SynologyParser.At(reply.Value, "data") is not { ValueKind: JsonValueKind.Object } data)
        {
            return Result.Failure<Dictionary<string, SynologyParser.Api>>(NasApiErrors.UnexpectedResponse);
        }

        Dictionary<string, SynologyParser.Api> apis = SynologyParser.Apis(data);

        _apis[endpoint.Id] = (endpoint.Address, apis);

        return apis;
    }

    private async Task<Result<string>> LoginAsync(
        NasEndpoint endpoint,
        Dictionary<string, SynologyParser.Api> apis,
        NasCredential credential,
        CancellationToken cancellationToken)
    {
        if (!apis.TryGetValue(SynologyParser.AuthApi, out SynologyParser.Api? auth) ||
            SynologyParser.Version(auth, AuthVersion) is not int version)
        {
            return Result.Failure<string>(NasApiErrors.UnexpectedResponse);
        }

        Dictionary<string, string> form = new()
        {
            ["api"] = SynologyParser.AuthApi,
            ["version"] = version.ToString(CultureInfo.InvariantCulture),
            ["method"] = "login",
            ["account"] = credential.Username,
            ["passwd"] = credential.Password,
            ["format"] = "sid",
        };

        Uri login = new(Base(endpoint), $"webapi/{auth.Path}");

        Result<JsonElement> reply = await SendAsync(
            new HttpRequestMessage(HttpMethod.Post, login) { Content = new FormUrlEncodedContent(form) },
            cancellationToken);

        if (reply.IsSuccess &&
            !SynologyParser.Succeeded(reply.Value) &&
            SynologyParser.IsMissingParameter(SynologyParser.ErrorCode(reply.Value)))
        {
            reply = await SendAsync(new HttpRequestMessage(HttpMethod.Get, new Uri(login, $"?{Query(form)}")), cancellationToken);
        }

        if (reply.IsFailure)
        {
            return Result.Failure<string>(reply.Error);
        }

        if (SynologyParser.Succeeded(reply.Value))
        {
            return SynologyParser.Text(SynologyParser.At(reply.Value, "data", "sid")) is string sid
                ? sid
                : Result.Failure<string>(NasApiErrors.UnexpectedResponse);
        }

        int? code = SynologyParser.ErrorCode(reply.Value);

        logger.LogDebug("A Synology sign-in was refused: {Code}", code);

        return Result.Failure<string>(SynologyParser.SignInError(code));
    }

    private static string Query(IEnumerable<KeyValuePair<string, string>> parameters) =>
        string.Join('&', parameters.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));

    private async Task<Result<JsonElement>> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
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
                    logger.LogDebug("A Synology request answered {StatusCode}.", (int)response.StatusCode);

                    return Result.Failure<JsonElement>((int)response.StatusCode is 401 or 403
                        ? NasApiErrors.ActionRefused
                        : NasApiErrors.UnexpectedResponse);
                }

                string body = await response.Content.ReadAsStringAsync(timeout.Token);

                using JsonDocument document = JsonDocument.Parse(body);

                return document.RootElement.ValueKind == JsonValueKind.Object
                    ? document.RootElement.Clone()
                    : Result.Failure<JsonElement>(NasApiErrors.UnexpectedResponse);
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return Result.Failure<JsonElement>(NasApiErrors.UnexpectedResponse);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<JsonElement>(NasApiErrors.Unreachable);
        }
        catch (HttpRequestException ex)
        {
            logger.LogDebug("A Synology request failed: {Reason}", ex.HttpRequestError);

            return Result.Failure<JsonElement>(NasApiErrors.Unreachable);
        }
    }

    private static Uri Base(NasEndpoint endpoint) => NasHttp.BaseUri(endpoint.Host, endpoint.Port, endpoint.UseHttps);
}
