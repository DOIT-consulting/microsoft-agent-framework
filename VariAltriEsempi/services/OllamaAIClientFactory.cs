using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OllamaSharp;

namespace AgentFrameworkSamples.Services;

internal class OllamaAIChatClientFactory(IConfiguration configuration) : IClientFactory
{
    public IChatClient CreateChatClient() =>
        ((IChatClient)GetOllamaClient(configuration.GetValue<string>("Providers:Ollama:ChatModelName")))
        .AsBuilder()
        .UseOpenTelemetry(configure: (cfg) => cfg.EnableSensitiveData = true)
        .Build();

    public IChatClient CreateResponsesClient() =>
        throw new NotSupportedException("The responses endpoint is not supported by Ollama");

    public IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddingClient() =>
        GetOllamaClient(configuration.GetValue<string>("Providers:Ollama:EmbeddingModelName"));

    public int ModelDimensions => 1536;

    private OllamaApiClient GetOllamaClient(string? modelName) =>
        new(new Uri("http://localhost:11434"), modelName ?? throw new InvalidOperationException("Must provide a model name"));
}