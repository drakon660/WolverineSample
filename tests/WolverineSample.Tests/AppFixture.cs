using Alba;
using JasperFx.CommandLine;
using JasperFx.Resources;
using Wolverine;
using Wolverine.Tracking;

namespace WolverineSample.Tests;

// One application host shared by every test in the "integration" collection.
public class AppFixture : IAsyncLifetime
{
    public IAlbaHost Host { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        // Required because Program.cs ends with RunJasperFxCommands(args)
        JasperFxEnvironment.AutoStartHost = true;

        // Same SQL Server container as the app (docker compose up -d), separate database.
        // Program.cs reads the connection string before the host is built, so set it via environment.
        Environment.SetEnvironmentVariable("ConnectionStrings__SqlServer",
            "Server=localhost,1433;Database=WolverineSample_Tests;User Id=sa;Password=Wolverine_Dev_123!;TrustServerCertificate=true");

        Host = await AlbaHost.For<Program>(x =>
        {
            x.ConfigureServices(services =>
            {
                services.RunWolverineInSoloMode();
                services.DisableAllExternalWolverineTransports();
            });
        });

        // Clear inbox/outbox/dead letter tables left over from earlier runs.
        await Host.ResetResourceState();
    }

    public async Task DisposeAsync()
    {
        await Host.StopAsync();
        await Host.DisposeAsync();
    }
}

[CollectionDefinition("integration")]
public class IntegrationCollection : ICollectionFixture<AppFixture>;

[Collection("integration")]
public abstract class IntegrationContext(AppFixture fixture)
{
    protected IAlbaHost Host => fixture.Host;

    // Sends an HTTP request and waits until every message it cascaded has been handled.
    // Pass assertNoExceptions: false when a test expects a handler or the request to throw.
    protected async Task<(ITrackedSession Tracked, IScenarioResult Result)> TrackedHttpCall(
        Action<Scenario> configure, bool assertNoExceptions = true)
    {
        IScenarioResult result = null!;

        var session = Host.TrackActivity();
        if (!assertNoExceptions)
        {
            session = session.DoNotAssertOnExceptionsDetected();
        }

        Func<IMessageContext, Task> action = async _ => result = await Host.Scenario(configure);
        var tracked = await session.ExecuteAndWaitAsync(action);

        return (tracked, result);
    }
}
