using CommunityToolkit.VectorData.SqliteVec;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;
using System.Diagnostics;
using Workflows.Models.AgentCommands;

namespace MafDemo.Workflows.Executors;

[SendsMessage(typeof(List<FindDestinationsResult?>))]
internal partial class DestinationFinder : Executor
{
    private const int MaxSuggestions = 3;
    private readonly AIAgent agent;

    internal DestinationFinder(IChatClient chatClient, IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator, IConfiguration configuration)
        : base(nameof(DestinationFinder))
    {
        AIContextProvider userInfoContextProvider = GetUserInfoContextProvider();
        AIContextProvider companyDocumentsContextProvider = GetCompanyDocumentsContextProvider(embeddingGenerator, configuration);

        agent = chatClient.AsAIAgent(new ChatClientAgentOptions
        {
            ChatOptions = new ChatOptions
            {
                Instructions =
                """
                You are a travel advisor. You must suggest only destinations
                that are listed in our company documents. If the user provides
                vague instructions, suggest the best locations available.
                You might need to infer that from the context that is provided to you.
                Don't list destinations that are not relevant. For instance, if the user is from Bali,
                i.e. a tropical island, the meaning of "exotic" will be different in that case.
                So, when you use the `Search` tool to find suitable locations, just must synthesize
                a brief description of the location (in english) use user might want to go to. Don't include the user
                departure location or any other informations because that might give you false results.
                If the user wants a trip in winter, describe hot weather destinations, and viceversa.
                Output all destination provided by the `Search` tool. For each one, output the name of the
                destination (only the name, in english, no other words), along with the departure location
                (also in english, only the name) and the date period indications.
                Don't ever use hypens or other symbols in destination names. Example: Bora Bora is correct. Bora-Bora is wrong.
                """,
                Reasoning = new ReasoningOptions { Effort = ReasoningEffort.None }
            },
            AIContextProviders = [userInfoContextProvider, companyDocumentsContextProvider]
        });
    }

    [MessageHandler]
    internal async ValueTask<List<FindDestinationsResult?>> HandleAsync(
        FindDestinationsCommand input,
        IWorkflowContext ctx,
        CancellationToken cancellationToken = default)
    {
        AgentResponse<List<FindDestinationsResult>> response = await agent.RunAsync<List<FindDestinationsResult>>(input.Prompt);

        List<FindDestinationsResult?> results = new(response.Result.Take(MaxSuggestions));
        results.AddRange(Enumerable.Range(0, MaxSuggestions - results.Count).Select(i => default(FindDestinationsResult?)));

        return results;
    }

    AIContextProvider GetUserInfoContextProvider()
    {
        return new UserInfoContextProvider();
    }

    AIContextProvider GetCompanyDocumentsContextProvider(IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator, IConfiguration configuration)
    {
        string? embeddingModelName = configuration.GetValue<string>($"Providers:OpenAI:EmbeddingModelName");
        string? travelDatabase = configuration.GetConnectionString("VectorDatabase");
        string rawDb = travelDatabase?.Replace("{embedding-model-name}", embeddingModelName) ?? "";
        string resolvedDb = File.Exists(rawDb) ? rawDb : (File.Exists(Path.Combine(AppContext.BaseDirectory, rawDb)) ? Path.Combine(AppContext.BaseDirectory, rawDb) : rawDb);
        string vectorDatabaseConnectionString = $"Data Source={resolvedDb}";

        return new TextSearchProvider(
            async (prompt, cancellationToken) =>
            {
                using SqliteVectorStore vectorStore = new(vectorDatabaseConnectionString);
                using VectorStoreCollection<Guid, Chunk> collection = vectorStore.GetCollection<Guid, Chunk>("chunks");

                ReadOnlyMemory<float> embedding = await embeddingGenerator.GenerateVectorAsync(prompt);
                return await collection
                    .SearchAsync(embedding, top: MaxSuggestions * 2, cancellationToken: cancellationToken)
                    .Select(result => result.Record.ToSearchResult())
                    .ToListAsync(cancellationToken);
            },
            new TextSearchProviderOptions
            {
                SearchTime = TextSearchProviderOptions.TextSearchBehavior.OnDemandFunctionCalling
            });
    }

    class UserInfoContextProvider : AIContextProvider
    {
        protected override ValueTask<AIContext> ProvideAIContextAsync(InvokingContext context, CancellationToken ct = default)
        {
            // TODO: get this info from the database or from the current authenticated context
            // IMPORTANT: ask the user for permission before using his data for this specific purpose.
            string userInfo = "The user is from Italy, male, 46 years old. He will most probably depart from Rome.";
            return ValueTask.FromResult(new AIContext { Instructions = userInfo });
        }
    }

    class Chunk
    {
        [VectorStoreKey]
        public Guid Id { get; set; } = Guid.NewGuid();

        [VectorStoreData]
        public string Text { get; set; } = string.Empty;

        [VectorStoreData]
        public string? SourceName { get; set; }

        [VectorStoreData]
        public string? SourceLink { get; set; }

        [VectorStoreVector(
            dimensions: 768,
            DistanceFunction = DistanceFunction.CosineDistance)]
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
}
