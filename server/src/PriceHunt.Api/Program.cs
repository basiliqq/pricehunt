using Microsoft.AspNetCore.SignalR;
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

builder.Services
    .AddControllers(options =>
    {
        // "page=abc" is reported under the parameter's own name, so the message only has to quote the value.
        // The built-in text names the C# property instead: "The value 'abc' is not valid for Page."
        options.ModelBindingMessageProvider.SetAttemptedValueIsInvalidAccessor((value, _) => $"'{value}' is not a valid value.");
    })
    .AddJsonOptions(options => ApiJson.Configure(options.JsonSerializerOptions));

// The controllers' responses are written with the MVC options above. The OpenAPI document and the problem
// details written by the exception handler read these options instead, so both get the same settings.
builder.Services.ConfigureHttpJsonOptions(options => ApiJson.Configure(options.SerializerOptions));

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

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
app.MapControllers();
app.MapHub<SearchHub>(SearchHub.Route);

await app.RunAsync();
