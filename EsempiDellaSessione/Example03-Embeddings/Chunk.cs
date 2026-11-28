using Microsoft.Agents.AI;
using Microsoft.Extensions.VectorData;

internal sealed class Chunk
{
    [VectorStoreKey]
    public string Key { get; set; } = string.Empty;

    [VectorStoreData]
    public string DocumentId { get; set; } = string.Empty;

    [VectorStoreData]
    public string Content { get; set; } = string.Empty;

    [VectorStoreData]
    public string? Context { get; set; }

    [VectorStoreVector(
        dimensions: 768,
        DistanceFunction = DistanceFunction.CosineDistance)]
    public ReadOnlyMemory<float> Embedding { get; set; }

    public TextSearchProvider.TextSearchResult ToSearchResult() =>
        new()
        {
            Text = Content,
            SourceName = Context,
            RawRepresentation = this
        };
}