using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Core.Storage;
using Helix.Application.Features.Storage.Contracts;
using Helix.Domain.Drives;
using Helix.Domain.Storage;
using Helix.Domain.Users;

namespace Helix.Application.Features.Storage.Queries;

public sealed class GetStorageForecasts(
    IStorageSampleRepository storageSampleRepository,
    IDriveRepository driveRepository,
    ILoggedInUser loggedInUser,
    IDateTimeProvider dateTimeProvider) : IHandler
{
    public const int WindowDays = StorageForecaster.WindowDays;

    public const int StaleAfterDays = StorageForecaster.StaleAfterDays;

    public async Task<Result<List<StorageForecast>>> Handle(CancellationToken cancellationToken = default)
    {
        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<List<StorageForecast>>(AuthenticationErrors.InvalidPermissions);
        }

        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow);

        List<StorageSample> samples = await storageSampleRepository.GetSinceAsync(
            loggedInUser.UserId,
            today.AddDays(-WindowDays),
            cancellationToken);

        if (samples.Count == 0)
        {
            return new List<StorageForecast>();
        }

        List<Drive> drives = await driveRepository.GetAsNoTrackingAsync(loggedInUser.UserId, cancellationToken);

        return StorageForecaster.Forecast(samples, drives, today);
    }
}
