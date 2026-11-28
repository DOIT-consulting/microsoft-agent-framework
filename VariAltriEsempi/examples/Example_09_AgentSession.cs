using System.Text.Json;
using AgentFrameworkSamples.Services;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace AgentFrameworkSamples.Examples;

/// <summary>
/// This example shows how to serialize a "session" and later resume it by deserializing it.
/// A session is populated only when it's explicly passed to agent in its RunAsync or RunStreamingAsync method.
/// </summary>
internal class Example_09_AgentSession(IClientFactory clientFactory) : IExample
{
    public string SamplePrompt => "Suggest an old european capital, then I will tell you if I like it as a touristic destination and you will describe it.";
    public async IAsyncEnumerable<object> SendAsync(string prompt)
    {
        using IChatClient chatClient = clientFactory.CreateChatClient();

        ChatClientAgent firstChatClientAgent = CreateAgentAsync(chatClient);

        AgentSession session = await firstChatClientAgent.CreateSessionAsync();
        IAsyncEnumerable<AgentResponseUpdate> firstResponse = firstChatClientAgent.RunStreamingAsync(prompt, session);
        await foreach (AgentResponseUpdate message in firstResponse) yield return message;

        JsonElement serializedSession = await firstChatClientAgent.SerializeSessionAsync(session);

        ChatClientAgent secondChatClientAgent = CreateAgentAsync(chatClient);
        session = await secondChatClientAgent.DeserializeSessionAsync(serializedSession);
        string otherPrompt = "I like it, describe it";
        IAsyncEnumerable<AgentResponseUpdate> secondResponse = secondChatClientAgent.RunStreamingAsync(otherPrompt, session);
        await foreach (AgentResponseUpdate message in secondResponse) yield return message;
    }

    private ChatClientAgent CreateAgentAsync(IChatClient chatClient) =>
        chatClient.AsAIAgent(
            options: new ChatClientAgentOptions
            {
                ChatOptions = new ChatOptions
                {
                    Instructions = """
                        Your are a travel guide and you will suggest touristic destinations.
                        """
                }
            });
}