using BuildingBlocks.AspNetCore;
using BuildingBlocks.AspNetCore.Authentication;
using BuildingBlocks.Lookups;
using BuildingBlocks.Messaging;
using BuildingBlocks.Validation;
using Identity.Contracts;
using Inventory.Contracts;
using Order.Api.Authorization;
using Order.Api.Health;
using Order.Api.Persistence;
using Product.Contracts;
using JasperFx;
using JasperFx.CodeGeneration;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.ErrorHandling;
using Wolverine.Http;
using Wolverine.RabbitMQ;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Order")
    ?? throw new InvalidOperationException("ConnectionStrings:Order is required.");
var rabbitMqUri = new Uri(builder.Configuration["RabbitMq:Uri"]
    ?? throw new InvalidOperationException("RabbitMq:Uri is required."));

builder.Services.AddBuildingBlocks();
builder.Services.AddBuildingBlocksPermissions<OrderPermissionProvider>();
builder.Services.AddSingleton<BuildingBlocks.AspNetCore.Errors.IExceptionProblemMapper, Order.Api.Ordering.NotEnoughStockProblemMapper>();
builder.Services.AddSingleton<BuildingBlocks.AspNetCore.Errors.IExceptionProblemMapper, Order.Api.Ordering.IdempotencyKeyProblemMapper>();
builder.Services.AddDbContextWithWolverineIntegration<OrderDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddSingleton<MigrationState>();
builder.Services.AddHostedService<StartupTasks>();
builder.Services.AddBuildingBlocksAuthentication(builder.Configuration);
builder.Services.AddHealthChecks().AddCheck<ReadinessCheck>(ReadinessCheck.Tag, tags: [ReadinessCheck.Tag]);
builder.Services.AddWolverineHttp();

builder.Host.UseWolverine(options =>
{
    options.ApplicationAssembly = typeof(Program).Assembly;
    options.UseBuildingBlocksMessaging(new MessagingSettings("order", connectionString, rabbitMqUri));
    options.UseBuildingBlocksPermissionInvalidation();
    options.UseBuildingBlocksValidation();
    options.SubscribeToEvent<TenantCreated>();
    options.SubscribeToEvent<UserRegistered>();
    options.SubscribeToEvent<UserDisabled>();
    options.SubscribeToEvent<ProductCreated>();
    options.SubscribeToEvent<ProductUpdated>();
    options.SubscribeToEvent<ProductArchived>();
    options.SubscribeToEvent<ProductRestored>();
    options.SubscribeToEvent<ProductAvailabilityChanged>();
    options.SubscribeToEvent<StockReserved>();
    options.SubscribeToEvent<StockReservationRejected>();
    options.PublishMessage<ReserveStock>().ToRabbitQueue("inventory");
    options.PublishMessage<ReleaseReservation>().ToRabbitQueue("inventory");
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
