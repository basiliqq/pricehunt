using Microsoft.AspNetCore.SignalR;
using PriceHunt.Api.Endpoints;
using PriceHunt.Api.ErrorHandling;
using PriceHunt.Api.Hubs;
using PriceHunt.Api.Serialization;
using PriceHunt.Application;
using PriceHunt.Infrastructure;
using PriceHunt.Infrastructure.Persistence;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Composition root: the only place that knows about every layer.
builder.Services
    .AddApplication(builder.Configuration)
    .AddInfrastructure(builder.Configuration, builder.Environment.ContentRootPath);

builder.Services.AddSingleton<ValidationHubFilter>();
builder.Services
    .AddSignalR(options => options.AddFilter<ValidationHubFilter>())
    .AddJsonProtocol(options => ApiJson.Configure(options.PayloadSerializerOptions));

// On shutdown SignalR cancels the running searches without waiting for them; this waits until they are stored.
builder.Services.AddSingleton<SearchesInFlight>();
builder.Services.AddHostedService<SearchDrainService>();

builder.Services.ConfigureHttpJsonOptions(options => ApiJson.Configure(options.SerializerOptions));

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// Binding failures (for example "page=abc") are thrown in every environment, so the exception handler
// can always answer with the same problem-details shape.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

var app = builder.Build();

// Creates the SQLite file and its schema on the first run, and applies new migrations on later ones.
await app.Services.InitializeDatabaseAsync();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapHealthChecks("/health");

app.MapGroup("/api")
    .MapSupplierEndpoints()
    .MapHistoryEndpoints();

app.MapHub<SearchHub>(SearchHub.Route);

await app.RunAsync();
