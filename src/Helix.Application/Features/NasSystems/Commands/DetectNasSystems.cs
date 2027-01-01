using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Data;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Abstractions.NasSystems;
using Helix.Application.Core.NasSystems;
using Helix.Application.Features.NasSystems.Contracts;
using Helix.Domain.Drives;
using Helix.Domain.NasSystems;
using Helix.Domain.Users;
using Microsoft.Extensions.Logging;

namespace Helix.Application.Features.NasSystems.Commands;

public sealed class DetectNasSystems(
    INasSystemRepository nasSystemRepository,
    IDriveRepository driveRepository,
    IDriveRouter driveRouter,
    IUnitOfWork unitOfWork,
    ILoggedInUser loggedInUser,
    INasSystemClient nasSystemClient,
    ILogger<DetectNasSystems> logger) : IHandler
{
    public sealed record Request(bool Force = false);

    public async Task<Result<NasDetectionReport>> Handle(Request request, CancellationToken cancellationToken = default)
    {
        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<NasDetectionReport>(AuthenticationErrors.InvalidPermissions);
        }

        List<Drive> drives = await driveRepository.GetAsNoTrackingAsync(loggedInUser.UserId, cancellationToken);
        List<NasSystem> known = await nasSystemRepository.GetAsync(loggedInUser.UserId, cancellationToken);

        IReadOnlyList<string> hosts = NasCredentials.HostsOf(drives);

        List<NasSystem> orphans = [.. known.Where(system => !hosts.Any(system.Serves))];

        IEnumerable<NasSystem> duplicates = known
            .Except(orphans)
            .GroupBy(system => system.Host, StringComparer.OrdinalIgnoreCase)
            .SelectMany(group => group
                .OrderByDescending(system => system.HasOwnCredentials)
                .ThenBy(system => system.CreatedOnUtc)
                .Skip(1));

        orphans.AddRange(duplicates);

        foreach (NasSystem orphan in orphans)
        {
            nasSystemRepository.Remove(orphan);
            nasSystemClient.Forget(orphan.Id);
        }

        string[] unknown = [.. hosts.Where(host => !known.Any(system => system.Serves(host)))];

        NasDetection?[] detections = await Task.WhenAll(unknown.Select(async host =>
        {
            string address = await NasRouting.AddressAsync(host, drives, driveRouter, cancellationToken);

            return await nasSystemClient.DetectAsync(address, request.Force, cancellationToken);
        }));

        List<NasSystem> found = [];

        for (int i = 0; i < unknown.Length; i++)
        {
            if (detections[i] is not NasDetection detection)
            {
                continue;
            }

            var system = NasSystem.Detected(loggedInUser.UserId, detection.Vendor, unknown[i], detection.Port, detection.UseHttps);

            nasSystemRepository.Insert(system);
            found.Add(system);

            logger.LogInformation("Found a {Vendor} NAS behind a drive's server.", detection.Vendor);
        }

        bool secured = await SwitchToHttpsAsync(known.Except(orphans), drives, request.Force, cancellationToken);

        if (found.Count > 0 || orphans.Count > 0 || secured)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new NasDetectionReport(found, orphans.Count);
    }

    private async Task<bool> SwitchToHttpsAsync(
        IEnumerable<NasSystem> systems,
        List<Drive> drives,
        bool force,
        CancellationToken cancellationToken)
    {
        NasSystem[] unencrypted = [.. systems.Where(system => !system.UseHttps && !system.AllowsPlainHttp)];

        NasDetection?[] detections = await Task.WhenAll(unencrypted.Select(async system =>
        {
            string address = await NasRouting.AddressAsync(system.Host, drives, driveRouter, cancellationToken);

            return await nasSystemClient.DetectAsync(address, force, cancellationToken);
        }));

        bool changed = false;

        for (int i = 0; i < unencrypted.Length; i++)
        {
            if (detections[i] is not { UseHttps: true } detection || detection.Vendor != unencrypted[i].Vendor)
            {
                continue;
            }

            unencrypted[i].Reach(detection.Port, useHttps: true);
            nasSystemClient.Forget(unencrypted[i].Id);
            changed = true;

            logger.LogInformation("A {Vendor} NAS now offers HTTPS, so Helix switched to it.", detection.Vendor);
        }

        return changed;
    }
}
