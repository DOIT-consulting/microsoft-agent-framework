using Microsoft.Extensions.AI;
using OllamaSharp;

namespace AgentFrameworkSamples.Clients;

internal static class OllamaClientFactory
{
    public static IChatClient CreateChatClient(IConfiguration configuration) =>
        ((IChatClient)GetOllamaClient("Chat", configuration))
        .AsBuilder()
        .UseOpenTelemetry(configure: (cfg) => cfg.EnableSensitiveData = true) // Set to false in production
        .Build();

    public static IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddingClient(IConfiguration configuration) =>
        GetOllamaClient("Embedding", configuration);

    public static object CreateDecisionClient(IConfiguration configuration) =>
        GetOllamaClient("Embedding", configuration);

    private static OllamaApiClient GetOllamaClient(string modelType, IConfiguration configuration) =>
        new(
            uri: new Uri(configuration.GetValue<string>($"Providers:Ollama:Endpoint")
                    ?? throw new InvalidOperationException("Must provide a model name")),
            defaultModel: configuration.GetValue<string>($"Providers:Ollama:{modelType}ModelName")
                    ?? throw new InvalidOperationException("Must provide a model name"));
}