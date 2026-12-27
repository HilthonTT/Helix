using Helix.Application;
using Helix.Infrastructure;
using Helix.Infrastructure.CommandLine;
using Helix.Infrastructure.Cryptography;
using Helix.Infrastructure.Database;
using Microsoft.Extensions.Logging;

namespace Helix.Tui.Startup;

internal sealed class TuiHost : IDisposable
{
    private readonly ServiceProvider? _services;

    private TuiHost(ServiceProvider? services, string? problem)
    {
        _services = services;
        Problem = problem;
    }

    public string? Problem { get; }

    public IServiceProvider Services =>
        _services ?? throw new InvalidOperationException("The host did not start.");

    public static async Task<TuiHost> StartAsync()
    {
        if (!DatabaseInitializer.Exists())
        {
            return new TuiHost(null, string.Format(AppResources.TuiNoData, DatabaseInitializer.Directory));
        }

        ServiceProvider services = new ServiceCollection()
            .AddApplication()
            .AddInfrastructure()
            .BuildServiceProvider();

        ILogger logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("Helix.Tui.Startup");

        try
        {
            await PasswordGenerator.InitializeAsync(logger);

            using IServiceScope scope = services.CreateScope();

            AppDbContext context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            if (!CommandPipe.IsHelixRunning())
            {
                DatabaseInitializer.Initialize(context, logger);
            }
            else if (DatabaseInitializer.HasPendingMigrations(context))
            {
                services.Dispose();

                return new TuiHost(null, AppResources.TuiCloseHelix);
            }

            logger.LogInformation("The terminal interface started.");

            return new TuiHost(services, null);
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "The terminal interface could not open the Helix database.");
            services.Dispose();

            return new TuiHost(null, ex.Message);
        }
    }

    public void Dispose() => _services?.Dispose();
}
