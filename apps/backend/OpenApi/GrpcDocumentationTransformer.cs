using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace OrderTracker.OpenApi;

public sealed class GrpcDocumentationTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info.Title = "Order Tracker — gRPC Streaming";
        document.Info.Description = """
            WatchOrder sends binary protobuf snapshots (ID, status, UTC timestamp, version) over HTTP/2.
            The stream emits the current snapshot, then newer versions, and completes on delivery.
            Use the REST advance operation below while watching the stream in a terminal.

            ```sh
            grpcurl -plaintext -import-path apps/backend/Protos -import-path "$HOME/.nuget/packages/microsoft.aspnetcore.grpc.jsontranscoding/11.0.1/content/protos" -proto orders.proto -d '{"orderId":"ORD-0001"}' localhost:5068 ordertracker.v1.OrderStreaming/WatchOrder
            ```
            """;
        // The built-in generator documents minimal APIs automatically. The transcoded
        // gRPC route requires explicit OpenAPI metadata on .NET 11.
        document.Paths["/grpc/orders/{order_id}"] = new OpenApiPathItem
        {
            Operations = new Dictionary<System.Net.Http.HttpMethod, OpenApiOperation>
            {
                [HttpMethod.Get] = new OpenApiOperation
                {
                    OperationId = "GetOrderGrpc",
                    Summary = "Get a gRPC order snapshot",
                    Description = "Invokes the unary ordertracker.v1.OrderStreaming/GetOrder RPC through JSON transcoding.",
                    Tags = new HashSet<OpenApiTagReference> { new("gRPC", document) },
                    Parameters = new List<IOpenApiParameter>
                    {
                        new OpenApiParameter
                        {
                            Name = "order_id",
                            In = ParameterLocation.Path,
                            Required = true,
                            Schema = new OpenApiSchema { Type = JsonSchemaType.String }
                        }
                    },
                    Responses = new OpenApiResponses
                    {
                        ["200"] = new OpenApiResponse
                        {
                            Description = "Current protobuf snapshot serialized as JSON.",
                            Content = new Dictionary<string, IOpenApiMediaType>
                            {
                                ["application/json"] = new OpenApiMediaType
                                {
                                    Schema = new OpenApiSchema
                                    {
                                        Type = JsonSchemaType.Object,
                                        Properties = new Dictionary<string, IOpenApiSchema>
                                        {
                                            ["id"] = new OpenApiSchema { Type = JsonSchemaType.String },
                                            ["status"] = new OpenApiSchema { Type = JsonSchemaType.String },
                                            ["updatedAt"] = new OpenApiSchema { Type = JsonSchemaType.String, Format = "date-time" },
                                            ["version"] = new OpenApiSchema { Type = JsonSchemaType.Integer, Format = "int64" }
                                        }
                                    },
                                    Example = System.Text.Json.Nodes.JsonNode.Parse(
                                        """{"id":"ORD-0001","status":"ORDER_STATUS_PREPARING","updatedAt":"2026-12-25T12:01:00Z","version":1}""")
                                }
                            }
                        },
                        ["404"] = new OpenApiResponse { Description = "Order not found (gRPC NOT_FOUND)." }
                    }
                }
            }
        };
        return Task.CompletedTask;
    }
}
