using FluentAssertions;
using Helix.Application.Abstractions.NasSystems;
using Helix.Domain.NasSystems;
using Helix.Infrastructure.NasSystems;

namespace Infrastructure.UnitTests.NasSystems;

public class NasSystemClientTests
{
    [Fact]
    public async Task Detect_Should_RememberAServerThatIsNotANas_UntilForced()
    {
        var qnap = new FakeVendor(new NasProbe(null, Answered: true));
        var client = new NasSystemClient(new Dictionary<NasVendor, INasVendorClient> { [NasVendor.Qnap] = qnap });

        (await client.DetectAsync("pc.local", force: false)).Should().BeNull();
        (await client.DetectAsync("PC.local", force: false)).Should().BeNull();
        qnap.Probes.Should().Be(1);

        await client.DetectAsync("pc.local", force: true);
        qnap.Probes.Should().Be(2);
    }

    [Fact]
    public async Task Detect_Should_ReturnTheVendorThatAnswered()
    {
        var detection = new NasDetection(NasVendor.Ugreen, 9443, true);
        var client = new NasSystemClient(new Dictionary<NasVendor, INasVendorClient>
        {
            [NasVendor.Qnap] = new FakeVendor(new NasProbe(null, Answered: true)),
            [NasVendor.Ugreen] = new FakeVendor(new NasProbe(detection, Answered: true)),
        });

        (await client.DetectAsync("nas.local", force: false)).Should().Be(detection);
    }

    [Fact]
    public async Task Detect_Should_ReturnASynology_WhenOnlyItsProbeAccepts()
    {
        var detection = new NasDetection(NasVendor.Synology, 5001, true);
        var client = new NasSystemClient(new Dictionary<NasVendor, INasVendorClient>
        {
            [NasVendor.Qnap] = new FakeVendor(new NasProbe(null, Answered: true)),
            [NasVendor.Ugreen] = new FakeVendor(NasProbe.Silent),
            [NasVendor.Synology] = new FakeVendor(new NasProbe(detection, Answered: true)),
        });

        (await client.DetectAsync("nas.local", force: false)).Should().Be(detection);
    }

    [Fact]
    public async Task Detect_Should_TryASilentServerAgain_NextTime()
    {
        var qnap = new FakeVendor(NasProbe.Silent);
        var client = new NasSystemClient(new Dictionary<NasVendor, INasVendorClient> { [NasVendor.Qnap] = qnap });

        await client.DetectAsync("192.168.1.6", force: false);
        await client.DetectAsync("192.168.1.6", force: false);

        qnap.Probes.Should().Be(2);
    }

    [Fact]
    public async Task Client_Should_NotSignInWithoutEncryption_UntilItWasAccepted()
    {
        var qnap = new FakeVendor(NasProbe.Silent);
        var client = new NasSystemClient(new Dictionary<NasVendor, INasVendorClient> { [NasVendor.Qnap] = qnap });
        var endpoint = new NasEndpoint(
            Guid.NewGuid(), NasVendor.Qnap, "192.0.2.10", 8080, false, [new NasCredential("admin", "secret")]);

        (await client.GetStatusAsync(endpoint)).Error.Should().Be(NasApiErrors.NotEncrypted);
        (await client.PowerAsync(endpoint, NasPowerAction.Restart)).Error.Should().Be(NasApiErrors.NotEncrypted);

        Func<Task> accepted = () => client.GetStatusAsync(endpoint with { AllowsPlainHttp = true });
        await accepted.Should().ThrowAsync<NotSupportedException>();
    }

    private sealed class FakeVendor(NasProbe answer) : INasVendorClient
    {
        public int Probes { get; private set; }

        public Task<NasProbe> ProbeAsync(string host, CancellationToken cancellationToken)
        {
            Probes++;
            return Task.FromResult(answer);
        }

        public Task<Result<NasSystemStatus>> GetStatusAsync(NasEndpoint endpoint, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Result> PowerAsync(NasEndpoint endpoint, NasPowerAction action, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void Forget(Guid nasSystemId)
        {
        }
    }
}
