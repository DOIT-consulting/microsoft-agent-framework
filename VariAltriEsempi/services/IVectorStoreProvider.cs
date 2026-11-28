using CommunityToolkit.VectorData.InMemory;
using Microsoft.Agents.AI;
using Microsoft.Extensions.VectorData;

namespace AgentFrameworkSamples.Services;

internal interface IVectorStoreProvider
{
    VectorStore Store { get; }
    VectorStoreCollection<string, Document> Collection { get; }
}

internal class InMemoryVectorStoreProvider : IVectorStoreProvider
{
    private readonly InMemoryVectorStore store;
    public InMemoryVectorStoreProvider(IClientFactory clientFactory)
    {
        store = new InMemoryVectorStore(new(){ EmbeddingGenerator = clientFactory.CreateEmbeddingClient() });
    }
    public VectorStore Store => store;

    public VectorStoreCollection<string, Document> Collection => store.GetCollection<string, Document>("Documents");
}

public sealed class Document
{
    [VectorStoreKey]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [VectorStoreData]
    public string Text { get; set; } = string.Empty;

    [VectorStoreData]
    public string? SourceName { get; set; }

    [VectorStoreData]
    public string? SourceLink { get; set; }

    [VectorStoreVector(
        dimensions: 1536,
        DistanceFunction = DistanceFunction.CosineSimilarity)]
    public ReadOnlyMemory<float> Embedding { get; set; }

    public TextSearchProvider.TextSearchResult ToSearchResult() =>
        new()
        {
            Text = Text,
            SourceName = SourceName,
            SourceLink = SourceLink,
            RawRepresentation = this
        };
}