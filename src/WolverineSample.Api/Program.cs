using JasperFx;
using JasperFx.Resources;
using Microsoft.EntityFrameworkCore;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.Http;
using Wolverine.SqlServer;
using WolverineSample.Api.Audit;
using WolverineSample.Api.Data;
using WolverineSample.Api.Email;
using WolverineSample.Api.Orders;
using WolverineSample.Api.Users;
using WolverineSample.Api.Validation;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("SqlServer")
    ?? throw new InvalidOperationException("ConnectionStrings:SqlServer is not configured.");

builder.Host.UseWolverine(opts =>
{
    // Inbox/outbox tables live in the same SQL Server database, in the "wolverine" schema.
    opts.PersistMessagesWithSqlServer(connectionString, "wolverine");

    // EF Core transactional middleware: any message handler that uses OrdersDbContext gets
    // SaveChangesAsync + commit, and its outgoing messages are written to the outbox inside the
    // same transaction, then delivered only after the commit succeeds.
    opts.UseEntityFrameworkCoreTransactions();
    opts.Policies.AutoApplyTransactions();

    // Local queues persist their messages, so nothing is lost if the process stops mid-flight.
    // Email retry/failure handling is set per handler in SendOrderNotificationHandler.Configure.
    opts.Policies.UseDurableLocalQueues();

    // Several handler classes for one message type run as independent chains: each gets its own
    // copy of the message, local queue, transaction and retry policy. (Wolverine 7.0 only has this mode.)
    opts.MultipleHandlerBehavior = MultipleHandlerBehavior.Separated;

    // Audit only the user feature: handlers whose message type is in the Users namespace
    // or below it (Users.Registration, i.e. the registration saga).
    var usersNamespace = typeof(AuthenticateUser).Namespace!;
    opts.Policies.AddMiddleware(typeof(AuditMiddleware), chain =>
        chain.MessageType.Namespace is { } ns && (ns == usersNamespace || ns.StartsWith(usersNamespace + ".")));

    // Validates IValidatable commands before their handler. Registered after the audit middleware,
    // so it runs inside the audit's try/finally: a validation failure is audited with IsSuccess = false.
    opts.Policies.AddMiddleware(typeof(ValidationMiddleware), chain =>
        chain.MessageType.IsAssignableTo(typeof(IValidatable)));
});

// Creates Wolverine's message storage tables on startup.
builder.Services.AddResourceSetupOnStartup();

// Singleton options let Wolverine's generated code construct the DbContext directly
// instead of falling back to service location (disallowed by default).
builder.Services.AddDbContext<OrdersDbContext>(options => options
        .UseSqlServer(connectionString)
        .UseAsyncSeeding((context, _, cancellationToken) => SeedData.SeedAsync(context, cancellationToken))
        .UseSeeding((context, _) => SeedData.SeedAsync(context, CancellationToken.None).GetAwaiter().GetResult()),
    optionsLifetime: ServiceLifetime.Singleton);

// Registered users + the UserRegistration saga. Wolverine finds the saga mapping here and wraps
// saga handlers in this context's transaction.
builder.Services.AddDbContext<UsersDbContext>(options => options.UseSqlServer(connectionString),
    optionsLifetime: ServiceLifetime.Singleton);

// A factory, not a scoped DbContext: AuditMiddleware creates its own instance per entry, and
// Wolverine's EF transaction middleware only attaches to handlers that take a DbContext directly.
builder.Services.AddDbContextFactory<AuditDbContext>(options => options.UseSqlServer(connectionString));

builder.Services.AddScoped<IOrderRepository, OrderRepository>();

builder.Services.AddSingleton<FakeAuthenticator>();
builder.Services.AddSingleton<FakeEmailSender>();
builder.Services.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<FakeEmailSender>());

// Wolverine.Http endpoints ([WolverineGet]/[WolverinePost] methods) + Swagger UI for them.
builder.Services.AddWolverineHttp();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Creates the database and the Orders tables if the database does not exist yet, then runs
// the seeding callbacks above. Runs before Wolverine starts, so its tables land in an existing database.
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<OrdersDbContext>().Database.EnsureCreatedAsync();

    await using var auditDb = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<AuditDbContext>>().CreateDbContextAsync();
    await auditDb.EnsureTablesAsync("audit.AuditEntries");

    await scope.ServiceProvider.GetRequiredService<UsersDbContext>().EnsureTablesAsync("users.Users");
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Finds every [WolverineGet]/[WolverinePost] method in this assembly and generates its endpoint code.
app.MapWolverineEndpoints();

// JasperFx command line: `dotnet run -- describe`, `dotnet run -- codegen preview`, etc.
return await app.RunJasperFxCommands(args);
