using System.Text.Json.Serialization;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using OrderTracker.Contracts.Health;
using OrderTracker.Endpoints.Orders;
using OrderTracker.Interfaces.Orders;
using OrderTracker.OpenApi;
using OrderTracker.Services.Orders;

var builder = WebApplication.CreateBuilder(args);

string? applicationInsightsConnectionString = builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"];
if (!string.IsNullOrWhiteSpace(applicationInsightsConnectionString))
{
    builder.Services.AddOpenTelemetry().UseAzureMonitor(options =>
        options.ConnectionString = applicationInsightsConnectionString);
}

builder.Services.AddGrpc().AddJsonTranscoding();
builder.Services.AddOpenApi(options =>
{
    options.AddOperationTransformer<ResponseExampleTransformer>();
    options.AddDocumentTransformer<GrpcDocumentationTransformer>();
});
builder.Services.AddSingleton<OrderBroadcaster>();
builder.Services.AddSingleton<IOrderStore, InMemoryOrderStore>();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

if (app.Environment.IsDevelopment() || app.Environment.IsStaging())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Order Tracker v1"));
}

app.UseGrpcWeb();
app.MapGrpcService<OrderStreamingService>().EnableGrpcWeb();
app.MapGet("/health", () => TypedResults.Ok(new HealthResponse("Healthy")))
    .WithName("GetHealth")
    .WithSummary("Check API health")
    .WithTags("Health")
    .Produces<HealthResponse>(StatusCodes.Status200OK);
app.MapCreateOrderEndpoint();
app.MapGetOrderEndpoint();
app.MapAdvanceOrderEndpoint();

app.Run();

public partial class Program;
