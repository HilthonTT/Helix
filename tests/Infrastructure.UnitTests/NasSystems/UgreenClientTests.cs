using FluentAssertions;
using Helix.Application.Abstractions.NasSystems;
using Helix.Domain.NasSystems;
using Helix.Infrastructure.NasSystems;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Text;

namespace Infrastructure.UnitTests.NasSystems;

public class UgreenClientTests
{
    [Fact]
    public async Task GetStatus_Should_ReportAnUnexpectedReply_WhenTheKeyHeaderIsMissing()
    {
        var client = new UgreenClient(new HttpClient(new StubHandler()), NullLogger<UgreenClient>.Instance);
        var endpoint = new NasEndpoint(
            Guid.NewGuid(), NasVendor.Ugreen, "192.0.2.30", 9443, true, [new NasCredential("admin", "secret")]);

        Result<NasSystemStatus> result = await client.GetStatusAsync(endpoint, CancellationToken.None);

        result.Error.Should().Be(NasApiErrors.UnexpectedResponse);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{ "code": 200 }""", Encoding.UTF8, "application/json"),
            });
    }
}
