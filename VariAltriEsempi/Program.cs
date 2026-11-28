using AgentFrameworkSamples.Examples;
using AgentFrameworkSamples.Services;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.Json;

await ExecuteAsync(example: 16);

#region Host
async Task ExecuteAsync(int example)
{
    HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);
    RegisterServices(builder.Services, builder.Configuration.GetValue<string>("Providers:Selected"));
    RegisterOpenTelemetry(builder.Services);
    RegisterExample(builder.Services, example);
    using IHost host = builder.Build();
    await host.StartAsync();
    await ExecuteExampleAsync(host.Services.GetRequiredService<IExample>());
    await host.StopAsync();
}

async Task ExecuteExampleAsync(IExample example)
{
    ActivitySource Activity = new("Experimental.Microsoft.Extensions.AI");
    using var activity = Activity.StartActivity($"Run {example.GetType().Name}");
    RenderPrompt(example.SamplePrompt);
    IAsyncEnumerable<object> response = example.SendAsync(example.SamplePrompt);
    await foreach (object item in response)
    {
        RenderItem(item);
    }

    activity?.Stop();
}

void RegisterExample(IServiceCollection services, int index)
{
    Type exampleType =
        Assembly
        .GetExecutingAssembly()
        .GetTypes()
        .Single(t => t.IsClass && t.IsAssignableTo(typeof(IExample)) && t.Name.Contains($"_{index:D2}_"));

    services.AddTransient(typeof(IExample), exampleType);
}

void RegisterServices(IServiceCollection services, string? model)
{
    services.AddTransient<IVectorStoreProvider, InMemoryVectorStoreProvider>();
    if ("OpenAI".Equals(model, StringComparison.InvariantCultureIgnoreCase))
    {
        services.AddTransient<IClientFactory, OpenAIChatClientFactory>();
    }
    else
    {
        services.AddTransient<IClientFactory, OllamaAIChatClientFactory>();   
    }
}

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
#endregion

#region Renderer
void RenderPrompt(string prompt)
{
    RenderMessage("User", prompt);
    Console.ForegroundColor = ConsoleColor.DarkGray;
    Console.WriteLine("> Thinking...");
    Console.ResetColor();
}

void RenderItem(object item)
{
    switch (item)
    {
        case ChatResponseUpdate chat:
            RenderChatMessage(chat.Role, chat.Text, chat.Contents);
            break;

        case AgentResponseUpdate agent:
            RenderChatMessage(agent.Role, agent.Text, agent.Contents);
            break;

        case WorkflowStartedEvent workflowStartedEvent:
            RenderMessage("Workflow", "Started");
            break;

        case ExecutorInvokedEvent executorInvokedEvent:
            RenderMessage(executorInvokedEvent.ExecutorId, $"<invoked> {JsonSerializer.Serialize(executorInvokedEvent.Data)}");
            break;

        case ExecutorCompletedEvent executorCompletedEvent:
            RenderMessage(executorCompletedEvent.ExecutorId, "<completed>");
            break;

        case WorkflowOutputEvent workflowOutputEvent:
            switch(workflowOutputEvent.Data)
            {
                case AgentResponseUpdate agent:
                    RenderChatMessage(agent.Role, agent.Text, agent.Contents);
                    break;

                default:
                    string output = workflowOutputEvent.Data switch
                    {
                        IEnumerable<ChatMessage> messages => messages.Last().Text,
                        _ => workflowOutputEvent.Data?.ToString() ?? "--"
                    };

                    RenderMessage("Workflow", $"<output> {output}");
                    break;
            }

            break;
    }
}

void RenderChatMessage(ChatRole? role, string text, IEnumerable<AIContent> contents)
{
    StringBuilder sb = new();

    if (!string.IsNullOrEmpty(text))
    {
        sb.Append(text);
    }
    else
    {
        foreach (AIContent aiContent in contents)
        {
            string line = aiContent switch
            {
                FunctionCallContent content => $"<Call tool {content.Name}> {JsonSerializer.Serialize(content.Arguments)}",
                FunctionResultContent content => $"{content.Result?.ToString()?.Replace("\n", "")}",
                UsageContent content => $"> Usage: {content.Details.InputTokenCount} input tokens, {content.Details.OutputTokenCount} output tokens",
                ToolApprovalRequestContent content => content.ToolCall switch
                {
                    FunctionCallContent functionCallContent => $"<Approve {functionCallContent.Name}> {string.Join(",", functionCallContent.Arguments?.Select(a => a.Key + ": " + a.Value) ?? [])}",
                    _ => "<Approve tool>"
                },
                _ => $"<{aiContent.GetType().Name}> {JsonSerializer.Serialize(aiContent.RawRepresentation)}"
            };

            sb.Append($"{line} ");
        }
    }

    RenderMessage(role?.ToString(), sb.ToString());
}

void RenderMessage(string? role, string text)
{
    if (role is "OutputMessages")
    {
        return; // Reduce verbosity
    }
    else if (role is not null)
    {
        Console.ForegroundColor = ConsoleColor.Magenta;
        Console.Write($"{role.Split('_').First().ToUpper()}: ");
        Console.ResetColor();
    }
    else
    {
        Console.ForegroundColor = ConsoleColor.DarkGray;
    }

    Console.WriteLine(text);
    Console.ResetColor();
}
#endregion
