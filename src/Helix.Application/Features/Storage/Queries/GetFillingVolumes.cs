using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Core.Storage;
using Helix.Application.Features.Storage.Contracts;
using Helix.Domain.Drives;
using Helix.Domain.Settings;
using Helix.Domain.Storage;
using Helix.Domain.Users;
using SettingsModel = Helix.Domain.Settings.Settings;

namespace Helix.Application.Features.Storage.Queries;

public sealed class GetFillingVolumes(
    IStorageSampleRepository storageSampleRepository,
    IDriveRepository driveRepository,
    ISettingsRepository settingsRepository,
    ILoggedInUser loggedInUser,
    IDateTimeProvider dateTimeProvider) : IHandler
{
    public const int FillingSoonDays = 14;

    public async Task<Result<StorageFillReport>> Handle(CancellationToken cancellationToken = default)
    {
        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<StorageFillReport>(AuthenticationErrors.InvalidPermissions);
        }

        SettingsModel? settings = await settingsRepository.GetByUserIdAsNoTrackingAsync(
            loggedInUser.UserId,
            cancellationToken);

        if (settings is null || settings.StorageAlertThresholdPercent <= 0)
        {
            return Result.Success(StorageFillReport.Empty);
        }

        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow);

        List<StorageSample> samples = await storageSampleRepository.GetSinceAsync(
            loggedInUser.UserId,
            today.AddDays(-StorageForecaster.WindowDays),
            cancellationToken);

        if (samples.Count == 0)
        {
            return Result.Success(StorageFillReport.Empty);
        }

        List<Drive> drives = await driveRepository.GetAsNoTrackingAsync(loggedInUser.UserId, cancellationToken);

        List<StorageForecast> forecasts = StorageForecaster.Forecast(samples, drives, today);

        return Result.Success(new StorageFillReport(
            [.. forecasts.Where(forecast => forecast.DaysUntilFull <= FillingSoonDays)],
            new HashSet<string>(
                forecasts.Where(forecast => forecast.BytesPerDay is not null).Select(forecast => forecast.VolumeId),
                StringComparer.Ordinal)));
    }
}
