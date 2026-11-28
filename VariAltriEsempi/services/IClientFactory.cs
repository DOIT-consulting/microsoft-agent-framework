using Microsoft.Extensions.AI;

namespace AgentFrameworkSamples.Services;

internal interface IClientFactory
{
    IChatClient CreateChatClient();
    IChatClient CreateResponsesClient(); // Newer enpoint, potentially supports hosted tools such as web search. See: 
    IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddingClient();
    int ModelDimensions { get; }
}