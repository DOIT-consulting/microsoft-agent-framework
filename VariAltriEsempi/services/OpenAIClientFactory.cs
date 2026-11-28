using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI;

namespace AgentFrameworkSamples.Services;

internal class OpenAIChatClientFactory(IConfiguration configuration) : IClientFactory
{
    public IChatClient CreateChatClient() =>
        new OpenAIClient(ApiKey)
            .GetChatClient(ChatModelName)
            .AsIChatClient()
            .AsBuilder()
            .Use(LoggingMiddleware, null)
            .UseOpenTelemetry(sourceName: "Experimental.Microsoft.Extensions.AI", configure: cfg => cfg.EnableSensitiveData = true)
            .ConfigureOptions(options =>
            {
                options.Reasoning = new ReasoningOptions
                {
                    Effort = ReasoningEffort.None
                };
            })
            .Build();

#pragma warning disable OPENAI001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
    public IChatClient CreateResponsesClient() =>
        new OpenAIClient(ApiKey)
            .GetResponsesClient()
            .AsIChatClient(defaultModelId: ChatModelName)
            .AsBuilder()
            .Use(LoggingMiddleware, null)
            .UseOpenTelemetry(sourceName: "Experimental.Microsoft.Extensions.AI", configure: cfg => cfg.EnableSensitiveData = true)
            .ConfigureOptions(options =>
            {
                options.Reasoning = new ReasoningOptions
                {
                    Effort = ReasoningEffort.None
                };
            })
            .Build();
#pragma warning restore OPENAI001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.

    private async Task<ChatResponse> LoggingMiddleware(IEnumerable<ChatMessage> messages, ChatOptions? options, IChatClient innerChatClient, CancellationToken cancellationToken)
    {
        return await innerChatClient.GetResponseAsync(
            messages,
            options,
            cancellationToken);
    }

    public int ModelDimensions => 1536;

    public IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddingClient() =>
        new OpenAIClient(ApiKey)
            .GetEmbeddingClient(EmbeddingModelName)
            .AsIEmbeddingGenerator(defaultModelDimensions: ModelDimensions)
            .AsBuilder()
            .UseOpenTelemetry(sourceName: "Experimental.Microsoft.Extensions.AI", configure: cfg => cfg.EnableSensitiveData = true)
            .Build();

    private string ApiKey =>
        configuration.GetValue<string>("Providers:OpenAI:ApiKey") ??
        configuration.GetValue<string>("OPENAI_API_KEY") ??
        throw new InvalidOperationException("Could not get the OpenAI Api Key");

    private string ChatModelName =>
        configuration.GetValue<string>("Providers:OpenAI:ChatModelName") ??
        throw new InvalidOperationException("Could not get the OpenAI Model name");

    private string EmbeddingModelName =>
        configuration.GetValue<string>("Providers:OpenAI:EmbeddingModelName") ??
        throw new InvalidOperationException("Could not get the OpenAI Model name");
}