using System.Text.Json.Serialization;
using OrderTracker.Endpoints.Orders;
using OrderTracker.Interfaces.Orders;
using OrderTracker.OpenApi;
using OrderTracker.Services.Orders;

var builder = WebApplication.CreateBuilder(args);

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
app.MapCreateOrderEndpoint();
app.MapGetOrderEndpoint();
app.MapAdvanceOrderEndpoint();

app.Run();

public partial class Program;
