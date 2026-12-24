using Helix.Application.Features.Auditlogs.Commands;
using Helix.Application.Features.Auditlogs.Queries;
using Helix.Application.Features.Diagnostics.Commands;
using Helix.Application.Features.DriveGroups.Commands;
using Helix.Application.Features.DriveGroups.Queries;
using Helix.Application.Features.Drives.Commands;
using Helix.Application.Features.Drives.Queries;
using Helix.Application.Features.Files.Commands;
using Helix.Application.Features.Files.Queries;
using Helix.Application.Features.NasSystems.Commands;
using Helix.Application.Features.NasSystems.Queries;
using Helix.Application.Features.Schedules.Commands;
using Helix.Application.Features.Schedules.Queries;
using Helix.Application.Features.Settings.Commands;
using Helix.Application.Features.Settings.Queries;
using Helix.Application.Features.Storage.Commands;
using Helix.Application.Features.Storage.Queries;
using Helix.Application.Features.SyncJobs.Commands;
using Helix.Application.Features.SyncJobs.Queries;
using Helix.Application.Features.Updates.Commands;
using Helix.Application.Features.Updates.Queries;
using Helix.Application.Features.Users.Commands;

namespace Helix.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services
            .AddAuditlogsHandlers()
            .AddDiagnosticsHandlers()
            .AddDriveGroupsHandlers()
            .AddDrivesHandlers()
            .AddFilesHandlers()
            .AddNasSystemsHandlers()
            .AddSchedulesHandlers()
            .AddSettingsHandlers()
            .AddStorageHandlers()
            .AddSyncJobsHandlers()
            .AddUpdatesHandlers()
            .AddUsersHandlers();

        return services;
    }

    private static IServiceCollection AddAuditlogsHandlers(this IServiceCollection services)
    {
        services.AddScoped<GetAuditlogs>();
        services.AddScoped<GetActivityTrend>();
        services.AddScoped<GetDropPattern>();
        services.AddScoped<PruneAuditlogs>();
        services.AddScoped<ExportAuditlogs>();

        return services;
    }

    private static IServiceCollection AddDiagnosticsHandlers(this IServiceCollection services)
    {
        services.AddScoped<ExportDiagnostics>();

        return services;
    }

    private static IServiceCollection AddDriveGroupsHandlers(this IServiceCollection services)
    {
        services.AddScoped<ConnectDriveGroup>();
        services.AddScoped<CreateDriveGroup>();
        services.AddScoped<DeleteDriveGroup>();
        services.AddScoped<GetDriveGroupById>();
        services.AddScoped<GetDriveGroups>();
        services.AddScoped<UpdateDriveGroup>();

        return services;
    }

    private static IServiceCollection AddDrivesHandlers(this IServiceCollection services)
    {
        services.AddScoped<ConnectAllDrives>();
        services.AddScoped<ConnectDrive>();
        services.AddScoped<ConnectDrives>();

        services.AddScoped<CreateDrive>();
        services.AddScoped<CreateDrives>();
        services.AddScoped<DeleteDrive>();
        services.AddScoped<DiagnoseDrive>();
        services.AddScoped<GetAvailableDriveLetters>();
        services.AddScoped<GetDriveById>();
        services.AddScoped<GetDriveReliability>();
        services.AddScoped<GetEstateReliability>();
        services.AddScoped<GetDrives>();
        services.AddScoped<GetUnmanagedMappings>();
        services.AddScoped<ListShares>();
        services.AddScoped<DiscoverServers>();
        services.AddScoped<LookUpMacAddress>();
        services.AddScoped<MarkDriveConnected>();
        services.AddScoped<UpdateDrive>();

        services.AddScoped<DisconnectDrive>();
        services.AddScoped<DisconnectAllDrives>();
        services.AddScoped<ReconnectDrive>();
        services.AddScoped<TestDriveConnection>();
        services.AddScoped<ChangeServerCredentials>();
        services.AddScoped<WakeDrive>();

        services.AddScoped<ExportDrives>();
        services.AddScoped<ImportDrives>();

        return services;
    }

    private static IServiceCollection AddFilesHandlers(this IServiceCollection services)
    {
        services.AddScoped<CompareFolders>();
        services.AddScoped<FindDuplicates>();
        services.AddScoped<MeasureFolder>();
        services.AddScoped<RemoveDuplicates>();

        return services;
    }

    private static IServiceCollection AddSchedulesHandlers(this IServiceCollection services)
    {
        services.AddScoped<CreateSchedule>();
        services.AddScoped<DeleteSchedule>();
        services.AddScoped<GetSchedules>();
        services.AddScoped<RunDueSchedules>();
        services.AddScoped<RunSchedule>();
        services.AddScoped<UpdateSchedule>();

        return services;
    }

    private static IServiceCollection AddSettingsHandlers(this IServiceCollection services)
    {
        services.AddScoped<GetSettings>();
        services.AddScoped<UpdateSettings>();

        return services;
    }

    private static IServiceCollection AddStorageHandlers(this IServiceCollection services)
    {
        services.AddScoped<GetStorageAlerts>();
        services.AddScoped<GetStorageForecasts>();
        services.AddScoped<GetFillingVolumes>();
        services.AddScoped<GetStorageHistory>();
        services.AddScoped<RecordStorageSamples>();

        return services;
    }

    private static IServiceCollection AddNasSystemsHandlers(this IServiceCollection services)
    {
        services.AddScoped<DetectNasSystems>();
        services.AddScoped<UpdateNasSystem>();
        services.AddScoped<TrustNasCertificate>();
        services.AddScoped<PowerNasSystem>();
        services.AddScoped<GetNasSystems>();
        services.AddScoped<GetNasSystemStatus>();
        services.AddScoped<GetNasHealth>();

        return services;
    }

    private static IServiceCollection AddSyncJobsHandlers(this IServiceCollection services)
    {
        services.AddScoped<CreateSyncJob>();
        services.AddScoped<DeleteSyncJob>();
        services.AddScoped<GetSyncJobs>();
        services.AddScoped<RunSyncJob>();
        services.AddScoped<UpdateSyncJob>();

        return services;
    }

    private static IServiceCollection AddUpdatesHandlers(this IServiceCollection services)
    {
        services.AddScoped<ApplyUpdate>();
        services.AddScoped<CheckForUpdates>();
        services.AddScoped<StageUpdate>();

        return services;
    }

    private static IServiceCollection AddUsersHandlers(this IServiceCollection services)
    {
        services.AddScoped<ChangeUserPassword>();
        services.AddScoped<CreateRecoveryKey>();
        services.AddScoped<LoginUser>();
        services.AddScoped<LogoutUser>();
        services.AddScoped<RegisterUser>();
        services.AddScoped<ResetPasswordWithRecoveryKey>();
        services.AddScoped<UnlockSession>();
        services.AddScoped<UpdateUser>();

        return services;
    }
}
