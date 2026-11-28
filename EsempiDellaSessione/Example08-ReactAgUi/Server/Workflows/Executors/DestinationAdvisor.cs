using AgentFrameworkSamples.Workflows.Models;
using CommunityToolkit.VectorData.SqliteVec;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;

namespace AgentFrameworkSamples.Workflows.Executors;

internal partial class DestinationAdvisor : Executor
{
    private readonly AIAgent agent;

    internal DestinationAdvisor(IChatClient chatClient, IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator, IConfiguration configuration)
        : base(nameof(DestinationAdvisor))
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
                Output all destination provided by the `Search` tool. For each one, output the name of the
                destination (only the name, in english, no other words), along with the departure location
                (also in english, only the name) and the date period indications.
                """,
                Reasoning = new ReasoningOptions { Effort = ReasoningEffort.None }
            },
            AIContextProviders = [userInfoContextProvider, companyDocumentsContextProvider]
        });
    }

    [MessageHandler]
    internal async ValueTask<List<DestinationSuggestion>> HandleAsync(
        UserPrompt input,
        IWorkflowContext ctx,
        CancellationToken cancellationToken = default)
    {
        AgentResponse<List<DestinationSuggestion>> response = await agent.RunAsync<List<DestinationSuggestion>>(input.Prompt);
        return response.Result;
    }

    AIContextProvider GetUserInfoContextProvider()
    {
        return new UserInfoContextProvider();
    }

    AIContextProvider GetCompanyDocumentsContextProvider(IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator, IConfiguration configuration)
    {
        string? selectedProvider = configuration.GetValue<string>("Providers:Selected");
        string? embeddingModelName = configuration.GetValue<string>($"Providers:{selectedProvider}:EmbeddingModelName");
        string? travelDatabase = configuration.GetConnectionString("VectorDatabase");
        string vectorDatabaseConnectionString = $"Data Source={travelDatabase?.Replace("{embedding-model-name}", embeddingModelName)}";

        return new TextSearchProvider(
            async (prompt, cancellationToken) =>
            {
                using SqliteVectorStore vectorStore = new(vectorDatabaseConnectionString);
                using VectorStoreCollection<Guid, Chunk> collection = vectorStore.GetCollection<Guid, Chunk>("chunks");

                ReadOnlyMemory<float> embedding = await embeddingGenerator.GenerateVectorAsync(prompt);
                return await collection
                    .SearchAsync(embedding, top: 3, cancellationToken: cancellationToken)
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
            string userInfo = $"The user is from Italy, male, 46 years old. He will most probably depart from Rome.";

            AIContext aiContext = new()
            {
                Instructions = userInfo
            };

            return ValueTask.FromResult(aiContext);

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
