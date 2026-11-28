using MafDemo.Routing;
using MafDemo.Clients;
using MafDemo.Workflows;
using AGUI.Abstractions;
using AGUI.Server;
using Microsoft.Agents.AI.DevUI;
using Microsoft.Agents.AI.Hosting;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using System.Text.Json;
using Microsoft.Agents.AI;
using MafDemo.Clients.DelegatingChatClients;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.AddChatClient(OpenAIClientFactory.CreateChatClient(builder.Configuration));
builder.Services.AddEmbeddingGenerator(OpenAIClientFactory.CreateEmbeddingClient(builder.Configuration));

builder.Services.AddAGUIServer();
builder.Services.AddOpenAIConversations();
builder.Services.AddOpenAIResponses();

// Register the travel workflow agent using Moreno's TravelBookingWorkflow and RouterAgent
builder.AddAIAgent("RouterAgent", (sp, _) =>
{
    var chatClient = sp.GetRequiredService<IChatClient>();
    var embeddings = sp.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>();
    var configuration = sp.GetRequiredService<IConfiguration>();

    Dictionary<AgenticRoute, Func<AIAgent>> routes = new()
    {
        { AgenticRoute.TravelBooking, () =>
            TravelBookingWorkflow.Create(configuration, chatClient, embeddings)
                .AsAIAgent("travel-workflow", "travel-workflow", includeWorkflowOutputsInResponse: true) },
        { AgenticRoute.Reject, () =>
            RejectWorkflow.Create(configuration, chatClient)
                .AsAIAgent("reject", "reject", includeWorkflowOutputsInResponse: true )},
    };

    return new RouterAgent(chatClient, routes);

}).WithInMemorySessionStore(withIsolation: false);

RegisterOpenTelemetry(builder.Services);

builder.AddDevUI();

var app = builder.Build();

app.UseCors();

var streamOptions = new AGUIStreamOptions()
    .MapContent(content =>
    {
        if (content is DataContent data)
        {
            using JsonDocument document = JsonDocument.Parse(data.Data.ToArray());
            if (document.RootElement.TryGetProperty("contentName", out JsonElement contentName))
            {
                return
                [
                    new CustomEvent
                    {
                        Name = contentName.GetString() ?? throw new InvalidOperationException("Data content does not have a content type"),
                        Value = document.RootElement.Clone(),
                    }
                ];
            }
        }

        return null; // Leave other content to normal mapping
    });

// Support both endpoint routes for backwards and forwards compatibility
app.MapAGUIServer("RouterAgent", "/travel-workflow")
    .WithMetadata(streamOptions);

app.MapAGUIServer("RouterAgent", "/aspNetSessionReactAgUi")
    .WithMetadata(streamOptions);

app.MapGet("/", () => "AG-UI Multi-Agent Travel Server is running. Endpoints: /travel-workflow, /aspNetSessionReactAgUi, /devui");

app.MapDevUI();
app.MapOpenAIConversations();
app.MapOpenAIResponses();

app.Run();

void RegisterOpenTelemetry(IServiceCollection services)
{
    services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("MAF"))
    .WithTracing(tracing =>
    {
        tracing
            .AddSource("MafDemo")
            .AddHttpClientInstrumentation()
            .AddOtlpExporter();
    })
    .WithMetrics(metrics =>
    {
        metrics
            .AddMeter("MafDemo")
            .AddMeter(TokenCounterChatClient.MeterName)
            .AddHttpClientInstrumentation()
            .AddOtlpExporter();
    })
    .WithLogging(logging =>
    {
        logging
            .AddOtlpExporter();
    });
}
