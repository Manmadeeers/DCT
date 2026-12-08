using System.Reflection.Emit;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Warehouse.Api.Consensus;
using Warehouse.Api.Data;
using Warehouse.Api.Infrastructure;
using Warehouse.Api.Services;
using Warehouse.Messaging;

var builder = WebApplication.CreateBuilder(args);

var appMode = Environment.GetEnvironmentVariable("APP_MODE") ?? "Development";
var appVersion = "lab10-v1";

builder.Services.AddControllers();

builder.Services.AddOptions<ConsensusOptions>()
    .Bind(builder.Configuration.GetSection("Consensus"))
    .Validate(
        options => options.Nodes.Length > 0 &&
                   options.Nodes.Select(node => node.Id).Distinct().Count() == options.Nodes.Length &&
                   options.Nodes.All(node => node.Id > 0 && Uri.IsWellFormedUriString(node.BaseUrl, UriKind.Absolute)),
        "Consensus nodes must have unique positive IDs and absolute URLs.")
    .ValidateOnStart();
builder.Services.AddHttpClient("consensus-cluster", client =>
    client.Timeout = TimeSpan.FromSeconds(3));
builder.Services.AddSingleton<ConsensusClusterClient>();

builder.Services.AddScoped<RequestExecution>();
builder.Services.AddScoped<RaceReservationService>();
builder.Services.AddScoped<SyncReservationService>();
builder.Services.AddScoped<SemaphoreReservationService>();
builder.Services.AddScoped<TransactionLabService>();

//INFO: in order to switch back to rabbitMQ uncomment this section and comment the section below
// builder.Services.Configure<RabbitOptions>(
//     builder.Configuration.GetSection("RabbitMQ"));

builder.Services.Configure<BrokerOptions>(
    builder.Configuration.GetSection("Broker"));


//INFO: in order to switch back to rabbitMQ uncomment this section and comment the section below
// builder.Services.AddHostedService<RabbitPublisherWorker>();

builder.Services.AddHostedService<BrokerPublisherWorker>();

builder.Services.AddSingleton<WarehouseEventBuffer>();

builder.Services.AddOptions<LabOptions>()
    .Bind(builder.Configuration.GetSection("Lab"))
    .Validate(
        options =>
            options.RequestDelaySeconds is >= 0 and <= 60 &&
            options.RaceDelaySeconds is >= 0 and <= 60,
        "Lab delays must be between 0 and 60 seconds.")
    .ValidateOnStart();

builder.Services.AddSingleton<NpgsqlMultiHostDataSource>(services =>
{
    var configuration =
        services.GetRequiredService<IConfiguration>();

    var connectionString =
        configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException(
            "ConnectionStrings:DefaultConnection is required.");

    return new NpgsqlDataSourceBuilder(connectionString)
        .BuildMultiHost();
});

builder.Services.AddSingleton<NpgsqlDataSource>(services =>
    services.GetRequiredService<NpgsqlMultiHostDataSource>()
        .WithTargetSession(TargetSessionAttributes.ReadWrite));

builder.Services.AddDbContext<WarehouseDbContext>(
    (services, options) =>
        options.UseNpgsql(
            services.GetRequiredService<NpgsqlDataSource>()));

builder.Services.AddSingleton<DatabaseAvailabilityMonitor>();

builder.Services.AddHostedService<DatabaseAvailabilityMonitor>(
    services =>
        services.GetRequiredService<DatabaseAvailabilityMonitor>());

builder.Services.AddScoped<WarehouseService>();
builder.Services.AddScoped<DomainEventLogger>();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddCors(options =>
{
    options.AddPolicy(
        "WarehouseClient",
        policy => policy
            .WithOrigins(
                "http://localhost:5500",
                "http://127.0.0.1:5500")
            .AllowAnyHeader()
            .AllowAnyMethod());
});

var app = builder.Build();

app.Logger.LogInformation(
    "Application mode: {AppMode}",
    appMode);

app.UseExceptionHandler();

app.UseMiddleware<ServerTimeMiddleware>();
app.UseMiddleware<ClientTaskMiddleware>();

app.UseCors("WarehouseClient");

app.UseSwagger();
app.UseSwaggerUI();

app.MapGet(
    "/api/config",
    () => Results.Ok(new
    {
        appMode,
        appVersion,
        15
    }));
app.MapControllers();

app.MapGet(
    "/health/databases",
    (DatabaseAvailabilityMonitor monitor) =>
        Results.Ok(monitor.Current));

app.MapGet(
    "/health",
    (DatabaseAvailabilityMonitor monitor) =>
    {
        var status = monitor.Current;

        return Results.Json(
            status,
            statusCode: status.Ready
                ? StatusCodes.Status200OK
                : StatusCodes.Status503ServiceUnavailable);
    });




app.Run();

public partial class Program;
