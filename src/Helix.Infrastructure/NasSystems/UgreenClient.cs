using Helix.Application.Abstractions.NasSystems;
using Helix.Domain.NasSystems;
using Microsoft.Extensions.Logging;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Helix.Infrastructure.NasSystems;

internal sealed class UgreenClient(HttpClient http, ILogger<UgreenClient> logger) : INasVendorClient
{
    private const string Machine = "ugreen/v1/sysinfo/machine/common";
    private const string SystemStatus = "ugreen/v1/desktop/components/data?id=desktop.component.SystemStatus";
    private const string Temperatures = "ugreen/v1/desktop/components/data?id=desktop.component.TemperatureMonitoring";
    private const string Stats = "ugreen/v1/taskmgr/stat/get_all";
    private const string Network = "ugreen/v1/taskmgr/stat/net";
    private const string Pools = "ugreen/v1/storage/pool/list";
    private const string Disks = "ugreen/v2/storage/disk/list";
    private const string FirmwareStatus = "ugreen/v1/firmware/status";
    private const string Reboot = "ugreen/v1/desktop/reboot";
    private const string PowerOff = "ugreen/v1/desktop/poweroff";

    private const int MinimumKeyBits = 1024;

    private readonly NasSessions _sessions = new();

    private static readonly (bool UseHttps, int Port)[] ProbePorts = [(true, NasVendors.UgreenHttpsPort), (false, NasVendors.UgreenHttpPort)];

    public Task<NasProbe> ProbeAsync(string host, CancellationToken cancellationToken) =>
        NasHttp.ProbeAsync(
            http,
            host,
            NasVendor.Ugreen,
            ProbePorts,
            root => new HttpRequestMessage(HttpMethod.Post, new Uri(root, "ugreen/v1/verify/check?token="))
            {
                Content = JsonContent.Create(new Dictionary<string, string> { ["username"] = string.Empty }),
            },
            IsUgreenReply,
            cancellationToken);

    public async Task<Result<NasSystemStatus>> GetStatusAsync(NasEndpoint endpoint, CancellationToken cancellationToken)
    {
        Result<JsonElement> machine = await RequestAsync(endpoint, HttpMethod.Get, Machine, cancellationToken, required: true);

        while (machine.IsFailure && machine.Error == NasApiErrors.ActionRefused && _sessions.HasUntriedCredential(endpoint))
        {
            machine = await RequestAsync(endpoint, HttpMethod.Get, Machine, cancellationToken, required: true);
        }

        if (machine.IsFailure)
        {
            return Result.Failure<NasSystemStatus>(machine.Error);
        }

        Task<JsonElement?> systemStatus = OptionalAsync(endpoint, SystemStatus, cancellationToken);
        Task<JsonElement?> stats = OptionalAsync(endpoint, Stats, cancellationToken);
        Task<JsonElement?> network = OptionalAsync(endpoint, Network, cancellationToken);
        Task<JsonElement?> pools = OptionalAsync(endpoint, Pools, cancellationToken);
        Task<JsonElement?> disks = OptionalAsync(endpoint, Disks, cancellationToken);
        Task<JsonElement?> temperatures = OptionalAsync(endpoint, Temperatures, cancellationToken);
        Task<NasFirmware?> firmware = FirmwareAsync(endpoint, cancellationToken);

        await Task.WhenAll(systemStatus, stats, network, pools, disks, temperatures, firmware);

        try
        {
            return UgreenParser.Parse(
                machine.Value,
                systemStatus.Result,
                stats.Result,
                network.Result,
                pools.Result,
                disks.Result,
                temperatures.Result,
                firmware.Result);
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException or OverflowException)
        {
            logger.LogWarning(ex, "A UGREEN status reply could not be read.");

            return Result.Failure<NasSystemStatus>(NasApiErrors.UnexpectedResponse);
        }
    }

    public async Task<Result> PowerAsync(NasEndpoint endpoint, NasPowerAction action, CancellationToken cancellationToken)
    {
        Result<JsonElement> result = await RequestAsync(
            endpoint,
            HttpMethod.Post,
            action == NasPowerAction.Restart ? Reboot : PowerOff,
            cancellationToken,
            requireData: false);

        return result.IsSuccess ? Result.Success() : Result.Failure(result.Error);
    }

    public void Forget(Guid nasSystemId) => _sessions.Forget(nasSystemId);

    private async Task<JsonElement?> OptionalAsync(NasEndpoint endpoint, string path, CancellationToken cancellationToken)
    {
        Result<JsonElement> result = await RequestAsync(endpoint, HttpMethod.Get, path, cancellationToken);
        if (result.IsSuccess)
        {
            return result.Value;
        }

        logger.LogDebug("An optional UGREEN reading was not available: {Reason}", result.Error.Code);

        return null;
    }

    private async Task<NasFirmware?> FirmwareAsync(NasEndpoint endpoint, CancellationToken cancellationToken)
    {
        if (_sessions.FirmwareIsFresh(endpoint.Id, out NasFirmware? cached))
        {
            return cached;
        }

        JsonElement? data = await OptionalAsync(endpoint, FirmwareStatus, cancellationToken);

        NasFirmware? firmware = data is JsonElement value ? UgreenParser.Firmware(value) : null;

        _sessions.RememberFirmware(endpoint.Id, firmware);

        return firmware;
    }

    private async Task<Result<JsonElement>> RequestAsync(
        NasEndpoint endpoint,
        HttpMethod method,
        string path,
        CancellationToken cancellationToken,
        bool requireData = true,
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
                return Result.Failure<JsonElement>(session.Error);
            }

            string separator = path.Contains('?', StringComparison.Ordinal) ? "&" : "?";
            Uri uri = new(Base(endpoint), $"{path}{separator}token={Uri.EscapeDataString(session.Value.Token)}");

            var request = new HttpRequestMessage(method, uri);
            if (method == HttpMethod.Post)
            {
                request.Content = JsonContent.Create(new { });
            }

            Result<JsonElement> reply = await SendAsync(request, cancellationToken);
            if (reply.IsFailure)
            {
                if (required && reply.Error == NasApiErrors.ActionRefused)
                {
                    _sessions.Refuse(endpoint, session.Value);
                }

                return reply;
            }

            int? code = NasValues.Int(UgreenParser.Text(UgreenParser.At(reply.Value, "code")));

            if (code == UgreenParser.SessionExpiredCode)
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

            JsonElement? data = UgreenParser.At(reply.Value, "data");

            if (!requireData)
            {
                return code is null or 0 or 200
                    ? reply.Value
                    : Result.Failure<JsonElement>(NasApiErrors.ActionRefused);
            }

            if (data is not { ValueKind: JsonValueKind.Object or JsonValueKind.Array } value)
            {
                return Result.Failure<JsonElement>(NasApiErrors.UnexpectedResponse);
            }

            return value;
        }

        return Result.Failure<JsonElement>(NasApiErrors.ActionRefused);
    }

    private async Task<Result<string>> LoginAsync(NasEndpoint endpoint, NasCredential credential, CancellationToken cancellationToken)
    {
        Result<string> key = await PublicKeyAsync(endpoint, credential, cancellationToken);
        if (key.IsFailure)
        {
            return Result.Failure<string>(key.Error);
        }

        string? encrypted = Encrypt(key.Value, credential.Password);
        if (encrypted is null)
        {
            return Result.Failure<string>(NasApiErrors.UnexpectedResponse);
        }

        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(Base(endpoint), "ugreen/v1/verify/login"))
        {
            Content = JsonContent.Create(new Dictionary<string, object>
            {
                ["is_simple"] = true,
                ["keepalive"] = true,
                ["otp"] = true,
                ["username"] = credential.Username,
                ["password"] = encrypted,
            }),
        };

        Result<JsonElement> reply = await SendAsync(request, cancellationToken);
        if (reply.IsFailure)
        {
            return Result.Failure<string>(reply.Error);
        }

        if (UgreenParser.Text(UgreenParser.At(reply.Value, "data", "token")) is string token)
        {
            return token;
        }

        bool twoStep = UgreenParser.At(reply.Value, "data", "token_id") is not null ||
                       (UgreenParser.Text(UgreenParser.At(reply.Value, "msg"))?.Contains("otp", StringComparison.OrdinalIgnoreCase) ?? false);

        return Result.Failure<string>(twoStep ? NasApiErrors.TwoStepVerification : NasApiErrors.SignInRejected);
    }

    private async Task<Result<string>> PublicKeyAsync(NasEndpoint endpoint, NasCredential credential, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(Base(endpoint), "ugreen/v1/verify/check?token="))
        {
            Content = JsonContent.Create(new Dictionary<string, string> { ["username"] = credential.Username }),
        };

        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(NasHttp.RequestTimeout);

        try
        {
            using (request)
            using (HttpResponseMessage response = await http.SendAsync(request, timeout.Token))
            {
                if (!response.IsSuccessStatusCode)
                {
                    return Result.Failure<string>(NasApiErrors.UnexpectedResponse);
                }

                return response.Headers.TryGetValues("x-rsa-token", out IEnumerable<string>? values) &&
                       values.FirstOrDefault() is string key
                    ? key
                    : Result.Failure<string>(NasApiErrors.UnexpectedResponse);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<string>(NasApiErrors.Unreachable);
        }
        catch (HttpRequestException ex)
        {
            logger.LogDebug("A UGREEN key request failed: {Reason}", ex.HttpRequestError);

            return Result.Failure<string>(NasApiErrors.Unreachable);
        }
    }

    private static bool IsUgreenReply(HttpResponseMessage response, string body)
    {
        if (response.Headers.Contains("x-rsa-token"))
        {
            return true;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(body);

            return document.RootElement.ValueKind == JsonValueKind.Object &&
                   document.RootElement.TryGetProperty("code", out _);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    internal static string? Encrypt(string publicKey, string password)
    {
        using RSA rsa = RSA.Create();

        if (!TryImport(rsa, publicKey) || rsa.KeySize < MinimumKeyBits)
        {
            return null;
        }

        try
        {
            byte[] cipher = rsa.Encrypt(Encoding.UTF8.GetBytes(password), RSAEncryptionPadding.Pkcs1);

            return Convert.ToBase64String(cipher);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static bool TryImport(RSA rsa, string publicKey)
    {
        string trimmed = publicKey.Trim();

        if (trimmed.Contains("-----BEGIN", StringComparison.Ordinal))
        {
            return TryPem(rsa, trimmed);
        }

        byte[] decoded;
        try
        {
            decoded = Convert.FromBase64String(trimmed);
        }
        catch (FormatException)
        {
            return false;
        }

        try
        {
            rsa.ImportSubjectPublicKeyInfo(decoded, out _);
            return true;
        }
        catch (CryptographicException)
        {
        }

        try
        {
            rsa.ImportRSAPublicKey(decoded, out _);
            return true;
        }
        catch (CryptographicException)
        {
        }

        return TryPem(rsa, Encoding.UTF8.GetString(decoded));
    }

    private static bool TryPem(RSA rsa, string pem)
    {
        try
        {
            rsa.ImportFromPem(pem);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or CryptographicException)
        {
            return false;
        }
    }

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
                    logger.LogDebug("A UGREEN request answered {StatusCode}.", (int)response.StatusCode);

                    return Result.Failure<JsonElement>((int)response.StatusCode is 401 or 403
                        ? NasApiErrors.ActionRefused
                        : NasApiErrors.UnexpectedResponse);
                }

                string body = await response.Content.ReadAsStringAsync(timeout.Token);

                using JsonDocument document = JsonDocument.Parse(body);

                return document.RootElement.Clone();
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
            logger.LogDebug("A UGREEN request failed: {Reason}", ex.HttpRequestError);

            return Result.Failure<JsonElement>(NasApiErrors.Unreachable);
        }
    }

    private static Uri Base(NasEndpoint endpoint) => NasHttp.BaseUri(endpoint.Host, endpoint.Port, endpoint.UseHttps);
}
