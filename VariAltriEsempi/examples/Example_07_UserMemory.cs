using AgentFrameworkSamples.Services;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace AgentFrameworkSamples.Examples;

/// <summary>
/// Like in the traditional RAG example, a context provider is useful when we want to implement a "memory" feature.
/// It acts BEFORE the model is invoked to inject user-specific data, the history of previous conversations or
/// dynamic instructions that can change between invocations, such as the time of day or the user's location.
/// It can also act AFTER the model has been invoked to summarize and store user preferefences in a vector database
/// for later reuse.
/// This example memorizes previous suggestions given to the user, so that they are not suggested again.
/// </summary>
internal class Example_07_UserMemory(IClientFactory clientFactory) : IExample
{
    public string SamplePrompt => "Suggest a new exotic touristic destination I've not heard about";
    private string[] AlreadySuggestedDestinations = ["Bali", "Kiribati", "Madagascar", "Indonesia"];
    public async IAsyncEnumerable<object> SendAsync(string prompt)
    {
        using IChatClient chatClient = clientFactory.CreateChatClient();

        // CustomUserMemoryProvider is a custom implementation of the AIContextProvider
        CustomUserMemoryProvider userMemoryProvider = new(
            userId: "User123",                           // The user id is not really used in this demo
            initialMemory: AlreadySuggestedDestinations, // Feed the initial data to the memory provider
            summarizeInstructions: "Extract just the name of the location that's been suggested",
            chatClient);

        ChatClientAgent chatClientAgent = chatClient.AsAIAgent(
            options: new ChatClientAgentOptions
            {
                ChatOptions = new ChatOptions
                {
                    Instructions = """
                        You are a travel guide. You need to provide informations about touristic destinations.
                        Use the memory context provider to suggest locations the user has not already heard about.
                        Once you suggest a new location, add it to memory so that you won't suggest it again.
                        """
                },
                AIContextProviders = [userMemoryProvider]
            });

        IAsyncEnumerable<AgentResponseUpdate> response = chatClientAgent.RunStreamingAsync(prompt);
        await foreach (AgentResponseUpdate message in response) yield return message;
    }
}