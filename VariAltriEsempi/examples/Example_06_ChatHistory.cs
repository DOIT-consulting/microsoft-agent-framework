using AgentFrameworkSamples.Services;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace AgentFrameworkSamples.Examples;

/// <summary>
/// This sample shows how to use the built-in class ChatHistoryMemoryProvider to persist chat messages in a vector store.
/// Relevant bits are then retrieved and injected in subsquent prompts in a dynamic RAG-like interaction.
/// </summary>
internal class Example_06_ChatHistory(IClientFactory clientFactory, IVectorStoreProvider vectorStoreProvider) : IExample
{
    public string SamplePrompt => "My favorite touristic destination is Iceland. Did I talk about this to you before?";
    public async IAsyncEnumerable<object> SendAsync(string prompt)
    {
        using IChatClient chatClient = clientFactory.CreateChatClient();

        ChatHistoryMemoryProvider chatHistoryMemoryProvider = new(
            vectorStore: vectorStoreProvider.Store,
            collectionName: "ChatMessages",
            vectorDimensions: clientFactory.ModelDimensions,
            stateInitializer: session => new ChatHistoryMemoryProvider.State(
                storageScope: new()
                {
                    UserId = "User123",
                    SessionId = Guid.NewGuid().ToString()
                },
                searchScope: new()
                {
                    UserId = "User123"
                }));

        ChatClientAgent firstInteractionAgent = CreateAgent(chatClient, chatHistoryMemoryProvider);
        IAsyncEnumerable<AgentResponseUpdate> firstAgentResponse = firstInteractionAgent.RunStreamingAsync(prompt);
        await foreach(AgentResponseUpdate message in firstAgentResponse) yield return message;

        ChatClientAgent secondInteractionAgent = CreateAgent(chatClient, chatHistoryMemoryProvider);
        IAsyncEnumerable<AgentResponseUpdate> secondAgentResponse = secondInteractionAgent.RunStreamingAsync(prompt);
        await foreach(AgentResponseUpdate message in secondAgentResponse) yield return message;
    }

    private ChatClientAgent CreateAgent(IChatClient chatClient, ChatHistoryMemoryProvider chatHistoryMemoryProvider) =>
        chatClient.AsAIAgent(
            options: new ChatClientAgentOptions
            {
                ChatOptions = new ChatOptions
                {
                    Instructions = """
                        You are a travel guide. You need to provide informations about touristic destinations.
                        Look at memories of previous conversations and reply accordingly. For instance, if they ask you
                        if you remember about a fact he might have talked you about, then say yes only if it's included
                        in the ##memories prompt.
                        """
                },
                AIContextProviders = [chatHistoryMemoryProvider]
            });
}