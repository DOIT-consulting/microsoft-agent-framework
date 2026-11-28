using MafDemo.Clients.DelegatingChatClients;
using Microsoft.Extensions.AI;
using OpenAI;

namespace MafDemo.Clients;

internal static class OpenAIClientFactory
{
    public static IChatClient CreateChatClient(IConfiguration configuration) =>
        new OpenAIClient(GetApiKey(configuration))
            .GetChatClient(GetChatModelName(configuration))
            .AsIChatClient()
            .AsBuilder()
            .UseOpenTelemetry(sourceName: "MafDemo", configure: cfg => cfg.EnableSensitiveData = true) // Set to false in production
            .Use(inner => new TokenCounterChatClient(inner))
            .ConfigureOptions(options =>
            {
                options.Reasoning = new ReasoningOptions
                {
                    Effort = ReasoningEffort.None
                };
            })
            .Build();

    public static IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddingClient(IConfiguration configuration) =>
        new OpenAIClient(GetApiKey(configuration))
            .GetEmbeddingClient(GetEmbeddingModelName(configuration))
            .AsIEmbeddingGenerator(defaultModelDimensions: 768) // The OpenAI model is really capable of 1536 dimensions
            .AsBuilder()
            .UseOpenTelemetry(sourceName: "MafDemo", configure: cfg => cfg.EnableSensitiveData = true)
            .Build();

    private static string GetApiKey(IConfiguration configuration) =>
        configuration.GetValue<string>("Providers:OpenAI:ApiKey") ??
        configuration.GetValue<string>("OPENAI_API_KEY") ??
        throw new InvalidOperationException("Could not get the OpenAI Api Key");

    private static string GetChatModelName(IConfiguration configuration) =>
        configuration.GetValue<string>("Providers:OpenAI:ChatModelName") ??
        throw new InvalidOperationException("Could not get the OpenAI Model name");

    private static string GetEmbeddingModelName(IConfiguration configuration) =>
        configuration.GetValue<string>("Providers:OpenAI:EmbeddingModelName") ??
        throw new InvalidOperationException("Could not get the OpenAI Model name");
}