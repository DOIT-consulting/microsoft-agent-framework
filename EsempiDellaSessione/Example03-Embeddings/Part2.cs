#:include ./Chunk.cs

using CommunityToolkit.VectorData.SqliteVec;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;
using OllamaSharp;

internal static class Part2
{
    internal static async Task SemanticSearchAsync(
        string userPrompt,
        string embeddingModel,
        string databasePath,
        string chatModel)
    {
        Console.WriteLine("PHASE 2. Semantic search");

        // Step 1. Create the embedding generator
        IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator =
            new OllamaApiClient(
                uriString: "http://localhost:11434",
                defaultModel: embeddingModel);

        // Step 2. Connect to the vector store
        using SqliteVectorStore vectorStore = new($"Data Source={ResolvePath(databasePath)}");
        using VectorStoreCollection<string, Chunk> collection = vectorStore.GetCollection<string, Chunk>("chunks");

        // Step 3. Create a search provider which will integrate the user's prompt with similar chunks
        AIContextProvider searchContextProvider = GetTextSearchProvider(collection, embeddingGenerator);

        // Step 4. Create the chat client
        IChatClient chatClient =
            new OllamaApiClient(
                uriString: "http://localhost:11434",
                defaultModel: chatModel);

        // Step 4. Create the agent and attach the context provider
        AIAgent agent = chatClient.AsAIAgent(
            new ChatClientAgentOptions
            {
                ChatOptions = new ChatOptions
                {
                    Instructions = """
                        You are a travel advisor. You must suggest only destinations
                        that are listed in our company documents. Be concise:
                        just output destination names and their source reference.
                        Don't list destinations that are not relevant. For instance,
                        if the user is from Bali, a tropical island, the meaning of exotic
                        will be different.
                        """,
                    Reasoning = new ReasoningOptions { Effort = ReasoningEffort.None }
                },
                AIContextProviders = [searchContextProvider] // Attach the search context provider
            });

        AgentResponse response = await agent.RunAsync(userPrompt);
        Console.WriteLine(response.Text);
    }

    internal static AIContextProvider GetTextSearchProvider(VectorStoreCollection<string, Chunk> collection, IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator)
    {
        AIContextProvider textSearchProvider = new TextSearchProvider(
            async (string query, CancellationToken ct) =>
            {
                ReadOnlyMemory<float> embedding = await embeddingGenerator.GenerateVectorAsync(query);
                return await collection.SearchAsync(embedding, top: 3, cancellationToken: ct)
                    .Select(e => e.Record.ToSearchResult())
                    .ToListAsync(ct);
            },
            new TextSearchProviderOptions
            {
                SearchTime = TextSearchProviderOptions.TextSearchBehavior.BeforeAIInvoke
            });

        return textSearchProvider;
    }

    internal async static Task<IEnumerable<TextSearchProvider.TextSearchResult>> SearchAsync(string query, VectorStoreCollection<string, Chunk> collection, IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator, CancellationToken cancellationToken)
    {
        ReadOnlyMemory<float> embedding = await embeddingGenerator.GenerateVectorAsync(query);
        return await collection.SearchAsync(embedding, top: 3, cancellationToken: cancellationToken)
            .Select(e => e.Record.ToSearchResult())
            .ToListAsync(cancellationToken);
    }

    static string ResolvePath(string relativePath, [System.Runtime.CompilerServices.CallerFilePath] string currentFilePath = "")
    {
        string currentDirectory = Path.GetDirectoryName(currentFilePath)
            ?? throw new InvalidOperationException("Could not determine current directory");
        return Path.Combine(currentDirectory, relativePath);
    }
}