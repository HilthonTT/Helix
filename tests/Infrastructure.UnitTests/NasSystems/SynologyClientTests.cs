using FluentAssertions;
using Helix.Application.Abstractions.NasSystems;
using Helix.Domain.NasSystems;
using Helix.Infrastructure.NasSystems;
using Microsoft.Extensions.Logging.Abstractions;
using System.Collections.Specialized;
using System.Net;
using System.Text;
using System.Web;

namespace Infrastructure.UnitTests.NasSystems;

public class SynologyClientTests
{
    private static readonly NasCredential Admin = new("admin", "pa+ss&word");

    private static NasEndpoint EndpointWith(params NasCredential[] credentials) =>
        new(Guid.NewGuid(), NasVendor.Synology, "192.0.2.20", 5001, true, credentials);

    private const string Info = """
        { "success": true, "data": {
          "SYNO.API.Info": { "path": "query.cgi", "minVersion": 1, "maxVersion": 1 },
          "SYNO.API.Auth": { "path": "entry.cgi", "minVersion": 1, "maxVersion": 7 },
          "SYNO.Core.System.Utilization": { "path": "foo.cgi", "minVersion": 1, "maxVersion": 1 },
          "SYNO.DSM.Info": { "path": "entry.cgi", "minVersion": 1, "maxVersion": 9 },
          "SYNO.Core.System": { "path": "entry.cgi", "minVersion": 1, "maxVersion": 3 },
          "SYNO.Storage.CGI.Storage": { "path": "entry.cgi", "minVersion": 1, "maxVersion": 1 },
          "SYNO.DSM.Network": { "path": "entry.cgi", "minVersion": 1, "maxVersion": 2 },
          "SYNO.Core.Upgrade.Server": { "path": "entry.cgi", "minVersion": 1, "maxVersion": 4 }
        } }
        """;

    private readonly List<string> _logins = [];
    private readonly List<string> _requests = [];
    private readonly List<string> _urls = [];

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json"),
    };

    private static HttpResponseMessage Ok(string data) => Json($$"""{ "success": true, "data": {{data}} }""");

    private static HttpResponseMessage Fail(int code) => Json($$"""{ "success": false, "error": { "code": {{code}} } }""");

    private sealed record Call(string Path, string? Api, string? Method, string? Version, string? Sid, NameValueCollection Values);

    private SynologyClient Client(Func<Call, HttpResponseMessage> respond) =>
        new(new HttpClient(new RoutedHandler(request =>
        {
            Uri uri = request.RequestUri!;
            _urls.Add(uri.PathAndQuery);

            string? form = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            NameValueCollection values = HttpUtility.ParseQueryString(form ?? uri.Query);

            var call = new Call(uri.AbsolutePath, values["api"], values["method"], values["version"], values["_sid"], values);

            if (call.Method == "login")
            {
                _logins.Add(request.Method + " " + (values["account"] ?? string.Empty));
            }
            else if (call.Api != "SYNO.API.Info")
            {
                _requests.Add($"{call.Path} {call.Api} {call.Method} v{call.Version} sid={call.Sid}");
            }

            return respond(call);
        })), NullLogger<SynologyClient>.Instance);

    private static HttpResponseMessage Healthy(Call call) => call switch
    {
        { Api: "SYNO.API.Info" } => Json(Info),
        { Method: "login" } => Ok($$"""{ "sid": "sid-{{call.Values["account"]}}" }"""),
        { Api: "SYNO.Core.System.Utilization" } => Ok(SynologyParserTests.UtilizationData),
        { Api: "SYNO.DSM.Info" } => Ok(SynologyParserTests.DsmInfoData),
        { Api: "SYNO.Core.System" } => Ok(SynologyParserTests.SystemInfoData),
        { Api: "SYNO.Storage.CGI.Storage" } => Ok(SynologyParserTests.StorageData),
        { Api: "SYNO.DSM.Network" } => Ok("""{ "hostname": "vault" }"""),
        { Api: "SYNO.Core.Upgrade.Server" } => Ok("""{ "update": { "available": true, "version": "DSM 7.2.2-72806 Update 4" } }"""),
        _ => Fail(102),
    };

    [Fact]
    public async Task GetStatus_Should_Discover_SignInByPost_AndSendTheSidEverywhere()
    {
        SynologyClient client = Client(call => Healthy(call));

        Result<NasSystemStatus> result = await client.GetStatusAsync(EndpointWith(Admin), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Model.Should().Be("DS920+");
        result.Value.DeviceName.Should().Be("vault");
        result.Value.Pools.Should().ContainSingle();
        result.Value.Disks.Should().HaveCount(2);
        result.Value.Firmware!.UpdateAvailable.Should().BeTrue();

        _logins.Should().Equal("POST admin");
        _urls.Should().NotContain(url => url.Contains("passwd", StringComparison.OrdinalIgnoreCase) ||
                                        url.Contains(Uri.EscapeDataString(Admin.Password), StringComparison.Ordinal));
        _requests.Should().OnlyContain(request => request.EndsWith("sid=sid-admin"));
        _requests.Should().Contain("/webapi/foo.cgi SYNO.Core.System.Utilization get v1 sid=sid-admin");
        _requests.Should().Contain(request => request.StartsWith("/webapi/entry.cgi SYNO.DSM.Info getinfo v2 "));
        _requests.Should().Contain(request => request.StartsWith("/webapi/entry.cgi SYNO.Core.Upgrade.Server check v2 "));
        _urls.Should().Contain(url => url.Contains("api=SYNO.Storage.CGI.Storage") && url.Contains("action=load_info"));
        _urls.Should().NotContain(url => url.Contains("Smart", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task GetStatus_Should_GiveUp_WhenDiscoveryIsForbidden()
    {
        SynologyClient client = Client(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));

        Result<NasSystemStatus> result = await Task
            .Run(() => client.GetStatusAsync(EndpointWith(Admin), CancellationToken.None))
            .WaitAsync(TimeSpan.FromSeconds(10));

        result.Error.Should().Be(NasApiErrors.UnexpectedResponse);
        _urls.Should().ContainSingle();
        _logins.Should().BeEmpty();
    }

    [Fact]
    public async Task Probe_Should_SurviveAnUnknownCharset()
    {
        SynologyClient client = Client(_ => UnknownCharset());

        NasProbe probe = await client.ProbeAsync("192.0.2.20", CancellationToken.None);

        probe.Detection.Should().BeNull();
        probe.Answered.Should().BeTrue();
    }

    [Fact]
    public async Task GetStatus_Should_SurviveAnUnknownCharset()
    {
        SynologyClient client = Client(_ => UnknownCharset());

        Result<NasSystemStatus> result = await client.GetStatusAsync(EndpointWith(Admin), CancellationToken.None);

        result.Error.Should().Be(NasApiErrors.UnexpectedResponse);
    }

    private static HttpResponseMessage UnknownCharset()
    {
        var content = new ByteArrayContent(Encoding.UTF8.GetBytes("<html></html>"));
        content.Headers.TryAddWithoutValidation("Content-Type", "text/html; charset=utf8");

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    [Fact]
    public async Task GetStatus_Should_SignInByGet_WhenThePostIsNotUnderstood()
    {
        SynologyClient client = Client(call => call switch
        {
            { Method: "login" } when _logins.Count == 1 => Fail(101),
            _ => Healthy(call),
        });

        Result<NasSystemStatus> result = await client.GetStatusAsync(EndpointWith(Admin), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _logins.Should().Equal("POST admin", "GET admin");
    }

    [Fact]
    public async Task GetStatus_Should_SignInAgain_WhenTheSessionIsUnknown()
    {
        int sessions = 0;
        bool expired = false;

        SynologyClient client = Client(call =>
        {
            if (call.Method == "login")
            {
                sessions++;
                return Ok($$"""{ "sid": "sid{{sessions}}" }""");
            }

            if (call.Api == "SYNO.Core.System.Utilization" && !expired)
            {
                expired = true;
                return Fail(119);
            }

            return Healthy(call);
        });

        Result<NasSystemStatus> result = await client.GetStatusAsync(EndpointWith(Admin), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _logins.Should().HaveCount(2);
        _requests.Where(request => request.Contains("SYNO.Core.System.Utilization")).Should()
            .Equal("/webapi/foo.cgi SYNO.Core.System.Utilization get v1 sid=sid1", "/webapi/foo.cgi SYNO.Core.System.Utilization get v1 sid=sid2");
    }

    [Fact]
    public async Task GetStatus_Should_MoveOnToTheNextAccount_WhenOneIsNotAnAdministrator()
    {
        NasEndpoint endpoint = EndpointWith(new NasCredential("share", "x"), Admin);

        SynologyClient client = Client(call => call switch
        {
            { Api: "SYNO.Core.System.Utilization", Sid: "sid-share" } => Fail(105),
            _ => Healthy(call),
        });

        Result<NasSystemStatus> first = await client.GetStatusAsync(endpoint, CancellationToken.None);
        Result<NasSystemStatus> second = await client.GetStatusAsync(endpoint, CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        _logins.Should().Equal("POST share", "POST admin");
    }

    [Fact]
    public async Task GetStatus_Should_ReportAnAccountThatIsNotAnAdministrator()
    {
        SynologyClient client = Client(call => call switch
        {
            { Api: "SYNO.Core.System.Utilization" } => Fail(105),
            _ => Healthy(call),
        });

        Result<NasSystemStatus> result = await client.GetStatusAsync(EndpointWith(new NasCredential("share", "x")), CancellationToken.None);

        result.Error.Should().Be(NasApiErrors.ActionRefused);
    }

    [Theory]
    [InlineData(400, "NasApi.SignInRejected")]
    [InlineData(401, "NasApi.SignInRejected")]
    [InlineData(402, "NasApi.ActionRefused")]
    [InlineData(403, "NasApi.TwoStepVerification")]
    [InlineData(404, "NasApi.TwoStepVerification")]
    [InlineData(406, "NasApi.TwoStepVerification")]
    [InlineData(410, "NasApi.SignInRejected")]
    [InlineData(999, "NasApi.UnexpectedResponse")]
    public async Task GetStatus_Should_MapSignInErrors(int code, string expected)
    {
        SynologyClient client = Client(call => call.Method == "login" ? Fail(code) : Healthy(call));

        Result<NasSystemStatus> result = await client.GetStatusAsync(EndpointWith(Admin), CancellationToken.None);

        result.Error.Code.Should().Be(expected);
        _requests.Should().BeEmpty();
    }

    [Fact]
    public async Task GetStatus_Should_StopSigningIn_WhenTheNasBlockedThisComputer()
    {
        NasEndpoint endpoint = EndpointWith(new NasCredential("share", "x"), Admin);
        SynologyClient client = Client(call => call.Method == "login" ? Fail(407) : Healthy(call));

        Result<NasSystemStatus> first = await client.GetStatusAsync(endpoint, CancellationToken.None);
        Result<NasSystemStatus> second = await client.GetStatusAsync(endpoint, CancellationToken.None);

        first.Error.Should().Be(NasApiErrors.AddressBlocked);
        second.Error.Should().Be(NasApiErrors.AddressBlocked);
        _logins.Should().Equal("POST share");

        client.Forget(endpoint.Id);
        await client.GetStatusAsync(endpoint, CancellationToken.None);

        _logins.Should().Equal("POST share", "POST share");
    }

    [Fact]
    public async Task GetStatus_Should_CheckFirmwareOnlyNowAndThen()
    {
        SynologyClient client = Client(call => Healthy(call));
        NasEndpoint endpoint = EndpointWith(Admin);

        await client.GetStatusAsync(endpoint, CancellationToken.None);
        Result<NasSystemStatus> second = await client.GetStatusAsync(endpoint, CancellationToken.None);

        second.Value.Firmware!.AvailableVersion.Should().Be("DSM 7.2.2-72806 Update 4");
        _requests.Count(request => request.Contains("SYNO.Core.Upgrade.Server")).Should().Be(1);
        _logins.Should().ContainSingle();
        _urls.Count(url => url.Contains("query=all")).Should().Be(1);
    }

    [Fact]
    public async Task GetStatus_Should_ReportAMissingRequiredApi_AsUnexpected()
    {
        SynologyClient client = Client(call => call.Api == "SYNO.API.Info"
            ? Json("""{ "success": true, "data": { "SYNO.API.Auth": { "path": "entry.cgi", "minVersion": 1, "maxVersion": 6 } } }""")
            : Healthy(call));

        Result<NasSystemStatus> result = await client.GetStatusAsync(EndpointWith(Admin), CancellationToken.None);

        result.Error.Should().Be(NasApiErrors.UnexpectedResponse);
    }

    [Fact]
    public async Task GetStatus_Should_ReportAConnectionFailure_AsUnreachable()
    {
        SynologyClient client = Client(_ => throw new HttpRequestException("refused"));

        Result<NasSystemStatus> result = await client.GetStatusAsync(EndpointWith(Admin), CancellationToken.None);

        result.Error.Should().Be(NasApiErrors.Unreachable);
    }

    [Theory]
    [InlineData(NasPowerAction.Restart, "reboot")]
    [InlineData(NasPowerAction.ShutDown, "shutdown")]
    public async Task Power_Should_UseVersionOne(NasPowerAction action, string method)
    {
        SynologyClient client = Client(call => call.Api == "SYNO.Core.System" && call.Method == method
            ? Json("""{ "success": true }""")
            : Healthy(call));

        Result result = await client.PowerAsync(EndpointWith(Admin), action, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _requests.Should().Equal($"/webapi/entry.cgi SYNO.Core.System {method} v1 sid=sid-admin");
    }

    [Fact]
    public async Task Probe_Should_AcceptTheApiInfoReply_OnHttpsFirst()
    {
        SynologyClient client = Client(_ => Json("""{ "success": true, "data": { "SYNO.API.Auth": { "path": "entry.cgi", "minVersion": 1, "maxVersion": 7 } } }"""));

        NasProbe probe = await client.ProbeAsync("192.0.2.20", CancellationToken.None);

        probe.Detection.Should().Be(new NasDetection(NasVendor.Synology, 5001, true));
    }

    [Fact]
    public async Task Probe_Should_PreferPlainHttp_WhenOnlyItAnswers()
    {
        SynologyClient plain = new(new HttpClient(new RoutedHandler(request => request.RequestUri!.Port == 5000
            ? Json("""{ "success": true, "data": { "SYNO.API.Auth": { "path": "entry.cgi" } } }""")
            : new HttpResponseMessage(HttpStatusCode.MovedPermanently))), NullLogger<SynologyClient>.Instance);

        NasProbe probe = await plain.ProbeAsync("192.0.2.20", CancellationToken.None);

        probe.Detection.Should().Be(new NasDetection(NasVendor.Synology, 5000, false));
    }

    [Theory]
    [InlineData("<QDocRoot><authPassed>0</authPassed></QDocRoot>")]
    [InlineData("""{ "code": 200, "msg": "ok" }""")]
    [InlineData("<html><body>router</body></html>")]
    [InlineData("""{ "success": false, "error": { "code": 102 } }""")]
    public async Task Probe_Should_RejectOtherServers(string body)
    {
        SynologyClient client = Client(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });

        NasProbe probe = await client.ProbeAsync("192.0.2.20", CancellationToken.None);

        probe.Detection.Should().BeNull();
        probe.Answered.Should().BeTrue();
    }

    private sealed class RoutedHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
