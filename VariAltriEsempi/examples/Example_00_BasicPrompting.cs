using System.Runtime.CompilerServices;
using AgentFrameworkSamples.Services;
using Microsoft.Extensions.AI;

namespace AgentFrameworkSamples.Examples;

/// <summary>
/// Simply provides a prompt to a LLM. Demonstrates the use of the IChatClient abstraction provided by Microsoft.Extensions.AI.
/// </summary>
internal class Example_00_BasicPrompting(IClientFactory clientFactory) : IExample
{
    public string SamplePrompt => "What's the capital of Italy?";
    public async IAsyncEnumerable<object> SendAsync(string prompt)
    {
        using IChatClient chatClient = clientFactory.CreateChatClient();
        IAsyncEnumerable<ChatResponseUpdate> response = chatClient.GetStreamingResponseAsync(prompt);
        await foreach(ChatResponseUpdate message in response) yield return message;
    }
}