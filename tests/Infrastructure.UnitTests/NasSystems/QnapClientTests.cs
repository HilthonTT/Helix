using FluentAssertions;
using Helix.Application.Abstractions.NasSystems;
using Helix.Domain.NasSystems;
using Helix.Infrastructure.NasSystems;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Text;

namespace Infrastructure.UnitTests.NasSystems;

public class QnapClientTests
{
    private static readonly NasEndpoint Endpoint = EndpointWith(new NasCredential("admin", "pa+ss"));

    private static NasEndpoint EndpointWith(params NasCredential[] credentials) =>
        new(Guid.NewGuid(), NasVendor.Qnap, "192.0.2.10", 8080, false, credentials);

    private readonly List<string> _logins = [];
    private readonly List<string> _requests = [];

    private static HttpResponseMessage Xml(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8, "text/xml"),
    };

    private QnapClient Client(Func<HttpRequestMessage, string?, HttpResponseMessage> respond) =>
        new(new HttpClient(new RoutedHandler(request =>
        {
            string? form = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();

            if (request.RequestUri!.AbsolutePath.EndsWith("authLogin.cgi", StringComparison.Ordinal))
            {
                _logins.Add(form ?? request.RequestUri.Query);
            }
            else
            {
                _requests.Add(request.RequestUri.PathAndQuery);
            }

            return respond(request, form);
        })), NullLogger<QnapClient>.Instance);

    [Fact]
    public async Task GetStatus_Should_SignIn_SendTheSid_AndSignInAgainWhenItExpires()
    {
        int sessions = 0;
        bool expiredOnce = false;

        QnapClient client = Client((request, _) =>
        {
            string path = request.RequestUri!.PathAndQuery;

            if (path.Contains("authLogin.cgi", StringComparison.Ordinal))
            {
                sessions++;
                return Xml($"<QDocRoot><authPassed>1</authPassed><authSid>sid{sessions}</authSid></QDocRoot>");
            }

            if (path.Contains("subfunc=sysinfo", StringComparison.Ordinal))
            {
                if (!expiredOnce)
                {
                    expiredOnce = true;
                    return Xml("<QDocRoot><authPassed>0</authPassed></QDocRoot>");
                }

                return Xml(QnapParserTests.SysInfo);
            }

            if (path.Contains("qsmart.cgi", StringComparison.Ordinal))
            {
                return Xml(QnapParserTests.Smart);
            }

            if (path.Contains("firm_update", StringComparison.Ordinal))
            {
                return Xml("<QDocRoot><func><ownContent><newVersion>5.2.2</newVersion></ownContent></func></QDocRoot>");
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        Result<NasSystemStatus> result = await client.GetStatusAsync(Endpoint, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Model.Should().Be("TS-464");
        result.Value.Disks.Should().HaveCount(2);
        result.Value.Firmware!.AvailableVersion.Should().Be("5.2.2");
        result.Value.Firmware.UpdateAvailable.Should().BeTrue();

        _logins.Should().HaveCount(2);
        _logins[0].Should().Contain("user=admin").And.Contain("pwd=" + Uri.EscapeDataString(Convert.ToBase64String(Encoding.UTF8.GetBytes("pa+ss"))));
        _requests.Should().Contain(path => path.Contains("subfunc=sysinfo") && path.EndsWith("&sid=sid1"));
        _requests.Where(path => !path.Contains("subfunc=sysinfo")).Should().OnlyContain(path => path.EndsWith("&sid=sid2"));
    }

    [Fact]
    public async Task GetStatus_Should_ReuseTheSession_AndCheckFirmwareOnlyNowAndThen()
    {
        QnapClient client = Client((request, _) => request.RequestUri!.PathAndQuery switch
        {
            string path when path.Contains("authLogin.cgi") => Xml("<QDocRoot><authSid>one</authSid></QDocRoot>"),
            string path when path.Contains("subfunc=sysinfo") => Xml(QnapParserTests.SysInfo),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        });

        await client.GetStatusAsync(Endpoint, CancellationToken.None);
        await client.GetStatusAsync(Endpoint, CancellationToken.None);

        _logins.Should().ContainSingle();
        _requests.Count(path => path.Contains("firm_update")).Should().Be(1);
    }

    [Fact]
    public async Task GetStatus_Should_ReportTwoStepVerification()
    {
        QnapClient client = Client((_, _) => Xml("<QDocRoot><authPassed>0</authPassed><need_2sv>1</need_2sv></QDocRoot>"));

        Result<NasSystemStatus> result = await client.GetStatusAsync(Endpoint, CancellationToken.None);

        result.Error.Should().Be(NasApiErrors.TwoStepVerification);
        _requests.Should().BeEmpty();
    }

    [Fact]
    public async Task GetStatus_Should_ReportARejectedPassword_AfterOneTry_WithoutPuttingItInTheAddress()
    {
        QnapClient client = Client((_, _) => Xml("<QDocRoot><authPassed>0</authPassed></QDocRoot>"));

        Result<NasSystemStatus> result = await client.GetStatusAsync(Endpoint, CancellationToken.None);

        result.Error.Should().Be(NasApiErrors.SignInRejected);
        _logins.Should().ContainSingle().Which.Should().StartWith("user=admin");
    }

    [Fact]
    public async Task GetStatus_Should_NotTryARejectedAccountAgain_ForAWhile()
    {
        QnapClient client = Client((_, _) => Xml("<QDocRoot><authPassed>0</authPassed></QDocRoot>"));

        await client.GetStatusAsync(Endpoint, CancellationToken.None);
        Result<NasSystemStatus> again = await client.GetStatusAsync(Endpoint, CancellationToken.None);

        again.Error.Should().Be(NasApiErrors.SignInRejected);
        _logins.Should().ContainSingle();
    }

    [Fact]
    public async Task GetStatus_Should_TryTheNextDriveAccount_WhenOneIsRejected()
    {
        NasEndpoint endpoint = EndpointWith(new NasCredential("guest", "wrong"), new NasCredential("admin", "pa+ss"));

        QnapClient client = Client((request, form) => request.RequestUri!.PathAndQuery switch
        {
            string path when path.Contains("authLogin.cgi") && (form ?? path).Contains("user=guest") =>
                Xml("<QDocRoot><authPassed>0</authPassed></QDocRoot>"),
            string path when path.Contains("authLogin.cgi") => Xml("<QDocRoot><authSid>admin-sid</authSid></QDocRoot>"),
            string path when path.Contains("subfunc=sysinfo") => Xml(QnapParserTests.SysInfo),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        });

        Result<NasSystemStatus> first = await client.GetStatusAsync(endpoint, CancellationToken.None);
        Result<NasSystemStatus> second = await client.GetStatusAsync(endpoint, CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        _logins.Count(login => login.Contains("user=guest")).Should().Be(1);
        _logins.Count(login => login.Contains("user=admin")).Should().Be(1);
        _requests.Should().OnlyContain(path => path.EndsWith("&sid=admin-sid"));
    }

    [Fact]
    public async Task GetStatus_Should_MoveOnToTheNextAccount_WhenOneMayNotReadTheStatus()
    {
        NasEndpoint endpoint = EndpointWith(new NasCredential("share", "x"), new NasCredential("admin", "pa+ss"));

        QnapClient client = Client((request, form) => request.RequestUri!.PathAndQuery switch
        {
            string path when path.Contains("authLogin.cgi") && (form ?? path).Contains("user=share") =>
                Xml("<QDocRoot><authSid>share-sid</authSid></QDocRoot>"),
            string path when path.Contains("authLogin.cgi") => Xml("<QDocRoot><authSid>admin-sid</authSid></QDocRoot>"),
            string path when path.Contains("subfunc=sysinfo") && path.EndsWith("share-sid") =>
                Xml("<QDocRoot><authPassed>0</authPassed></QDocRoot>"),
            string path when path.Contains("subfunc=sysinfo") => Xml(QnapParserTests.SysInfo),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        });

        Result<NasSystemStatus> result = await client.GetStatusAsync(endpoint, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Model.Should().Be("TS-464");
        _logins.Count(login => login.Contains("user=share")).Should().Be(2);
    }

    [Fact]
    public async Task GetStatus_Should_AskForAnAccount_WhenThereIsNone()
    {
        QnapClient client = Client((_, _) => Xml("<QDocRoot><authSid>one</authSid></QDocRoot>"));

        Result<NasSystemStatus> result = await client.GetStatusAsync(EndpointWith(), CancellationToken.None);

        result.Error.Should().Be(NasSystemErrors.NoCredentials);
        _logins.Should().BeEmpty();
    }

    [Fact]
    public async Task Probe_Should_FindTheQnapLoginPage_OnTheFirstPortThatAnswers()
    {
        QnapClient client = Client((request, _) => request.RequestUri!.Port == 8080
            ? Xml("<QDocRoot><authPassed>0</authPassed></QDocRoot>")
            : throw new HttpRequestException("refused"));

        NasProbe probe = await client.ProbeAsync("192.0.2.10", CancellationToken.None);

        probe.Detection.Should().Be(new NasDetection(NasVendor.Qnap, 8080, false));
    }

    [Fact]
    public async Task Probe_Should_IgnoreAWebServerThatIsNotQnap()
    {
        QnapClient client = Client((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html><body>router</body></html>", Encoding.UTF8, "text/html"),
        });

        NasProbe probe = await client.ProbeAsync("192.0.2.10", CancellationToken.None);

        probe.Detection.Should().BeNull();
        probe.Answered.Should().BeTrue();
    }

    [Fact]
    public async Task Probe_Should_SayNothingAnswered_WhenTheServerIsSilent()
    {
        QnapClient client = Client((_, _) => throw new HttpRequestException("timed out"));

        NasProbe probe = await client.ProbeAsync("192.0.2.10", CancellationToken.None);

        probe.Should().Be(NasProbe.Silent);
    }

    [Fact]
    public async Task GetStatus_Should_ReportAPageThatIsNotQnap_AsUnexpected()
    {
        QnapClient client = Client((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html><body>router</body></html>", Encoding.UTF8, "text/html"),
        });

        Result<NasSystemStatus> result = await client.GetStatusAsync(Endpoint, CancellationToken.None);

        result.Error.Should().Be(NasApiErrors.UnexpectedResponse);
    }

    [Fact]
    public async Task GetStatus_Should_ReportAConnectionFailure_AsUnreachable()
    {
        QnapClient client = Client((_, _) => throw new HttpRequestException("refused"));

        Result<NasSystemStatus> result = await client.GetStatusAsync(Endpoint, CancellationToken.None);

        result.Error.Should().Be(NasApiErrors.Unreachable);
    }

    [Fact]
    public async Task Power_Should_AskForARestart()
    {
        QnapClient client = Client((request, _) => request.RequestUri!.PathAndQuery.Contains("authLogin.cgi")
            ? Xml("<QDocRoot><authSid>one</authSid></QDocRoot>")
            : new HttpResponseMessage(HttpStatusCode.OK));

        Result result = await client.PowerAsync(Endpoint, NasPowerAction.Restart, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _requests.Should().ContainSingle().Which.Should()
            .StartWith("/cgi-bin/sys/sysRequest.cgi?subfunc=power_mgmt").And.Contain("apply=restart").And.EndWith("&sid=one");
    }

    [Fact]
    public void BaseUri_Should_BracketAnIpv6Address()
    {
        NasHttp.BaseUri("fe80::1", 8080, false).ToString().Should().Be("http://[fe80::1]:8080/");
    }

    private sealed class RoutedHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
