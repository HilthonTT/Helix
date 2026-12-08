using Helix.Application.Abstractions.NasSystems;
using Helix.Domain.NasSystems;
using System.Collections.Concurrent;

namespace Helix.Infrastructure.NasSystems;

internal sealed class NasSessions
{
    public static readonly TimeSpan FirmwareCheckInterval = TimeSpan.FromHours(6);

    public static readonly TimeSpan RejectionLifetime = TimeSpan.FromMinutes(30);

    private readonly ConcurrentDictionary<Guid, (string Address, NasSession Session)> _sessions = new();

    private readonly ConcurrentDictionary<(Guid Id, string Address, NasCredential Credential), (DateTime Until, Error Error)> _rejected = new();

    private readonly ConcurrentDictionary<(Guid Id, string Address), DateTime> _blocked = new();

    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _gates = new();

    private readonly ConcurrentDictionary<Guid, (DateTime CheckedOnUtc, NasFirmware? Firmware)> _firmware = new();

    private readonly Func<DateTime> _utcNow;

    public NasSessions(Func<DateTime>? utcNow = null)
    {
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
    }

    public async Task<Result<NasSession>> SessionAsync(
        NasEndpoint endpoint,
        Func<NasCredential, CancellationToken, Task<Result<string>>> login,
        CancellationToken cancellationToken)
    {
        if (Current(endpoint) is NasSession known)
        {
            return known;
        }

        SemaphoreSlim gate = _gates.GetOrAdd(endpoint.Id, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);

        try
        {
            if (Current(endpoint) is NasSession raced)
            {
                return raced;
            }

            if (endpoint.Credentials.Count == 0)
            {
                return Result.Failure<NasSession>(NasSystemErrors.NoCredentials);
            }

            if (IsBlocked(endpoint))
            {
                return Result.Failure<NasSession>(NasApiErrors.AddressBlocked);
            }

            Error? refusal = null;

            foreach (NasCredential credential in endpoint.Credentials)
            {
                if (RejectionOf(endpoint, credential) is Error remembered)
                {
                    refusal = Worse(refusal, remembered);
                    continue;
                }

                Result<string> token = await login(credential, cancellationToken);
                if (token.IsSuccess)
                {
                    var session = new NasSession(credential, token.Value);

                    _sessions[endpoint.Id] = (endpoint.Address, session);

                    return session;
                }

                if (token.Error == NasApiErrors.AddressBlocked)
                {
                    _blocked[(endpoint.Id, endpoint.Address)] = _utcNow() + RejectionLifetime;

                    return Result.Failure<NasSession>(token.Error);
                }

                if (!IsRefusal(token.Error))
                {
                    return Result.Failure<NasSession>(token.Error);
                }

                Reject(endpoint, credential, token.Error);
                refusal = Worse(refusal, token.Error);
            }

            return Result.Failure<NasSession>(refusal ?? NasApiErrors.SignInRejected);
        }
        finally
        {
            gate.Release();
        }
    }

    public void Drop(NasEndpoint endpoint, NasSession session)
    {
        if (_sessions.TryGetValue(endpoint.Id, out var entry) && entry.Session == session)
        {
            _sessions.TryRemove(endpoint.Id, out _);
        }
    }

    public void Refuse(NasEndpoint endpoint, NasSession session)
    {
        Drop(endpoint, session);
        Reject(endpoint, session.Credential, NasApiErrors.ActionRefused);
    }

    public bool HasUntriedCredential(NasEndpoint endpoint) =>
        !IsBlocked(endpoint) && endpoint.Credentials.Any(credential => RejectionOf(endpoint, credential) is null);

    public bool FirmwareIsFresh(Guid id, out NasFirmware? firmware)
    {
        if (_firmware.TryGetValue(id, out var entry) && _utcNow() - entry.CheckedOnUtc < FirmwareCheckInterval)
        {
            firmware = entry.Firmware;
            return true;
        }

        firmware = null;
        return false;
    }

    public void RememberFirmware(Guid id, NasFirmware? firmware) => _firmware[id] = (_utcNow(), firmware);

    public void Forget(Guid id)
    {
        _sessions.TryRemove(id, out _);
        _firmware.TryRemove(id, out _);

        foreach (var key in _rejected.Keys.Where(key => key.Id == id))
        {
            _rejected.TryRemove(key, out _);
        }

        foreach (var key in _blocked.Keys.Where(key => key.Id == id))
        {
            _blocked.TryRemove(key, out _);
        }
    }

    internal static bool IsRefusal(Error error) =>
        error == NasApiErrors.SignInRejected ||
        error == NasApiErrors.TwoStepVerification ||
        error == NasApiErrors.ActionRefused;

    private NasSession? Current(NasEndpoint endpoint) =>
        _sessions.TryGetValue(endpoint.Id, out var entry) &&
        entry.Address == endpoint.Address &&
        endpoint.Credentials.Contains(entry.Session.Credential)
            ? entry.Session
            : null;

    private bool IsBlocked(NasEndpoint endpoint)
    {
        var key = (endpoint.Id, endpoint.Address);

        if (!_blocked.TryGetValue(key, out DateTime until))
        {
            return false;
        }

        if (until > _utcNow())
        {
            return true;
        }

        _blocked.TryRemove(key, out _);
        return false;
    }

    private void Reject(NasEndpoint endpoint, NasCredential credential, Error error) =>
        _rejected[(endpoint.Id, endpoint.Address, credential)] = (_utcNow() + RejectionLifetime, error);

    private Error? RejectionOf(NasEndpoint endpoint, NasCredential credential)
    {
        var key = (endpoint.Id, endpoint.Address, credential);

        if (!_rejected.TryGetValue(key, out var entry))
        {
            return null;
        }

        if (entry.Until > _utcNow())
        {
            return entry.Error;
        }

        _rejected.TryRemove(key, out _);
        return null;
    }

    private static Error Worse(Error? current, Error next)
    {
        if (current is null)
        {
            return next;
        }

        int Rank(Error error) =>
            error == NasApiErrors.ActionRefused ? 3 :
            error == NasApiErrors.TwoStepVerification ? 2 : 1;

        return Rank(next) > Rank(current) ? next : current;
    }
}
