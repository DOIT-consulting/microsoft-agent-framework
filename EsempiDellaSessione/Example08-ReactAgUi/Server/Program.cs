using AgentFrameworkSamples.Agents;
using AgentFrameworkSamples.Clients;
using AgentFrameworkSamples.Workflows;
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

// Register OpenAI clients
builder.Services.AddChatClient(OpenAIClientFactory.CreateChatClient(builder.Configuration));
builder.Services.AddEmbeddingGenerator(OpenAIClientFactory.CreateEmbeddingClient(builder.Configuration));

// Alternatively, register Ollama clients
// builder.Services.AddChatClient(OllamaClientFactory.CreateChatClient(builder.Configuration));
// builder.Services.AddEmbeddingGenerator(OllamaClientFactory.CreateEmbeddingClient(builder.Configuration));

builder.Services.AddAGUIServer();
builder.Services.AddOpenAIResponses();
builder.Services.AddOpenAIConversations();

// Workflow workflow = TravelBookingWorkflow.Create(chatClient, embeddingGenerator);
// AIAgent agent = workflow.AsAIAgent("travel-workflow", "travel-workflow");
builder.AddDevUI();

builder.AddAIAgent("travel-workflow", (sp, _) =>
{
    var chatClient = sp.GetRequiredService<IChatClient>();
    var embeddings = sp.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>();
    var configuration = sp.GetRequiredService<IConfiguration>();

    return new RouterAgent("travel-workflow", () =>
        TravelBookingWorkflow.Create(configuration, chatClient, embeddings)
            .AsAIAgent("travel-workflow", "travel-workflow", includeWorkflowOutputsInResponse: true));
}).WithInMemorySessionStore(withIsolation: false); // TODO: scope to the authenticated user and use a proper session store in production

RegisterOpenTelemetry(builder.Services);

var app = builder.Build();

app.UseCors();

// Map DevUI and OpenAI protocol endpoints
app.MapDevUI();
app.MapOpenAIResponses();
app.MapOpenAIConversations();

var streamOptions = new AGUIStreamOptions()
    .MapContent(content =>
    {
        if (content is DataContent data)
        {
            using JsonDocument document = JsonDocument.Parse(data.Data.ToArray());
            return
            [
                new CustomEvent
                {
                    Name = "completion_report",
                    Value = document.RootElement.Clone(),
                }
            ];
        }

        return null; // Leave other content to the normal mapping.
    });

app.MapAGUIServer("travel-workflow", "/aspNetSessionReactAgUi")
    .WithMetadata(streamOptions);

app.MapGet("/", () => "AG-UI Agent Server is running. Endpoint: /aspNetSessionReactAgUi");

app.Run();


void RegisterOpenTelemetry(IServiceCollection services)
{
    services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("MAF"))
    .WithTracing(tracing =>
    {
        tracing
            .AddSource("Experimental.Microsoft.Extensions.AI")
            .AddHttpClientInstrumentation(options =>
            {
                /*options.EnrichWithHttpRequestMessage = async (activity, httpRequestMessage) =>
                {
                    if (httpRequestMessage.Content != null)
                    {
                        string body = await httpRequestMessage.Content.ReadAsStringAsync();
                        activity.SetTag("http.request.body", body);
                    }
                };
                options.EnrichWithHttpResponseMessage = async (activity, httpResponseMessage) =>
                {
                    if (httpResponseMessage.Content != null)
                    {
                        string body = await httpResponseMessage.Content.ReadAsStringAsync();
                        activity.SetTag("http.response.body", body);
                    }
                };*/
            })
            .AddOtlpExporter();
    })
    .WithMetrics(metrics =>
    {
        metrics
            .AddMeter("Experimental.Microsoft.Extensions.AI")
            .AddHttpClientInstrumentation()
            .AddOtlpExporter();
    })
    .WithLogging(logging =>
    {
        logging
            .AddOtlpExporter();
    });
}