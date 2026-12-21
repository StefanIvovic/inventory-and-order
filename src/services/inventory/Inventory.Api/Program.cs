using BuildingBlocks.AspNetCore;
using BuildingBlocks.AspNetCore.Authentication;
using BuildingBlocks.Lookups;
using BuildingBlocks.Messaging;
using BuildingBlocks.Validation;
using Identity.Contracts;
using Inventory.Api.Authorization;
using Inventory.Api.Health;
using Inventory.Api.Persistence;
using Inventory.Api.Stock;
using Inventory.Contracts;
using JasperFx;
using JasperFx.CodeGeneration;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Product.Contracts;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.ErrorHandling;
using Wolverine.Http;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Inventory")
    ?? throw new InvalidOperationException("ConnectionStrings:Inventory is required.");
var rabbitMqUri = new Uri(builder.Configuration["RabbitMq:Uri"]
    ?? throw new InvalidOperationException("RabbitMq:Uri is required."));

builder.Services.AddBuildingBlocks();
builder.Services.AddBuildingBlocksPermissions<InventoryPermissionProvider>();
builder.Services.AddDbContextWithWolverineIntegration<InventoryDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddSingleton<BuildingBlocks.AspNetCore.Errors.IExceptionProblemMapper, UniqueViolationMapper>();
builder.Services.AddSingleton<BuildingBlocks.AspNetCore.Errors.IExceptionProblemMapper, IdempotencyKeyProblemMapper>();
builder.Services.AddSingleton<BuildingBlocks.AspNetCore.Errors.IExceptionProblemMapper, StockReservedProblemMapper>();
builder.Services.AddSingleton<MigrationState>();
builder.Services.AddHostedService<StartupTasks>();
builder.Services.AddBuildingBlocksAuthentication(builder.Configuration);
builder.Services.AddHealthChecks().AddCheck<ReadinessCheck>(ReadinessCheck.Tag, tags: [ReadinessCheck.Tag]);
builder.Services.AddWolverineHttp();

builder.Host.UseWolverine(options =>
{
    options.ApplicationAssembly = typeof(Program).Assembly;
    options.UseBuildingBlocksMessaging(new MessagingSettings("inventory", connectionString, rabbitMqUri));
    options.UseBuildingBlocksPermissionInvalidation();
    options.UseBuildingBlocksValidation();
    options.SubscribeToEvent<TenantCreated>();
    options.SubscribeToEvent<UserRegistered>();
    options.SubscribeToEvent<UserDisabled>();
    options.SubscribeToEvent<ProductCreated>();
    options.SubscribeToEvent<ProductUpdated>();
    options.SubscribeToEvent<ProductArchived>();
    options.SubscribeToEvent<ProductRestored>();
    options.PublishEvent<StockChanged>();
    options.PublishEvent<ProductAvailabilityChanged>();
    options.PublishEvent<StockReserved>();
    options.PublishEvent<StockReservationRejected>();
    options.Policies.OnException<DbUpdateException>()
        .RetryWithCooldown(TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(250), TimeSpan.FromSeconds(1));
    options.ListenToServiceQueue();
#if DEBUG
    options.CodeGeneration.TypeLoadMode = TypeLoadMode.Dynamic;
#else
    options.CodeGeneration.TypeLoadMode = TypeLoadMode.Static;
#endif
});

builder.Services.AddHostedService<StartupCompletion>();

var app = builder.Build();
app.UseBuildingBlocksAuthentication();
app.UseLookupCaching();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadinessCheck.Tag) }).AllowAnonymous();
app.MapWolverineEndpoints();

return await app.RunJasperFxCommands(args);

public partial class Program;
