#:include ./Chunk.cs

using CommunityToolkit.VectorData.SqliteVec;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DataIngestion;
using Microsoft.ML.Tokenizers;
using OllamaSharp;

internal static class Part1
{
    internal static async Task CreateAndStoreEmbeddingsAsync(
        string documentsPath,
        string embeddingModel,
        string databasePath)
    {
        IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator =
            new OllamaApiClient(
                uriString: "http://localhost:11434",
                defaultModel: embeddingModel);

        IngestionDocumentReader reader = new MarkdownReader();

        Tokenizer tokenizer = TiktokenTokenizer.CreateForEncoding("cl100k_base");
        IngestionChunkerOptions options = new(tokenizer)
        {
            MaxTokensPerChunk = 1000,
            OverlapTokens = 100
        };

        IngestionChunker<string> chunker = new HeaderChunker(options);

        using SqliteVectorStore vectorStore = new(
            $"Data Source={ResolvePath(databasePath)};Pooling=false",
            new() { EmbeddingGenerator = embeddingGenerator });

        // await vectorStore.GetDynamicCollection("chunks").EnsureCollectionExistsAsync();
        var collection = vectorStore.GetCollection<string, Chunk>("chunks");
        await collection.EnsureCollectionDeletedAsync();
        await collection.EnsureCollectionExistsAsync();

        // Set dimensionCount to match nomic-embed-text (768)
        using VectorStoreWriter<string> writer = new(vectorStore, dimensionCount: 768, new() { CollectionName = "chunks", DistanceFunction = Microsoft.Extensions.VectorData.DistanceFunction.CosineDistance });

        // 3. Create and Configure the Pipeline (Without Enrichers)
        // (Ensure your `reader` instance—such as a Markdig document reader—is initialized above)
        using IngestionPipeline<string> pipeline = new(reader, chunker, writer);

        IngestionResult[] results = await pipeline
                      .ProcessAsync(new DirectoryInfo(ResolvePath(documentsPath)), searchPattern: "*.md")
                      .ToArrayAsync();
        // 4. Process Markdown Documents
        await foreach (IngestionResult result in pipeline.ProcessAsync(new DirectoryInfo(ResolvePath(documentsPath)), searchPattern: "*.md"))
        {
            Console.WriteLine($"Completed processing '{result.DocumentId}'. Succeeded: '{result.Succeeded}'.");
        }
    }

    static string ResolvePath(string relativePath, [System.Runtime.CompilerServices.CallerFilePath] string currentFilePath = "")
    {
        string currentDirectory = Path.GetDirectoryName(currentFilePath)
            ?? throw new InvalidOperationException("Could not determine current directory");
        return Path.Combine(currentDirectory, relativePath);
    }
}