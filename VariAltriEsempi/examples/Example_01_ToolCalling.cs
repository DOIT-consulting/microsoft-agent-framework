using AgentFrameworkSamples.Services;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace AgentFrameworkSamples.Examples;

/// <summary>
/// Creates an agent from a LLM and equips it with a simple addition tool and instructions to use it.
/// </summary>
internal class Example_01_ToolCalling(IClientFactory clientFactory) : IExample
{
    public string SamplePrompt => "What's 3 + 4?";
    public async IAsyncEnumerable<object> SendAsync(string prompt)
    {
        using IChatClient chatClient = clientFactory.CreateChatClient();
        AITool additionTool = AIFunctionFactory.Create(
            (int a, int b) => a + b,
            name: "addition",
            description: "Adds two integers together.");

        ChatClientAgent chatClientAgent = chatClient.AsAIAgent(
            instructions: """
                The user might ask you to perform integer additions: always use the `addition` tool.
                Do not perform the calculation yourself.
            """,
            tools: [additionTool]
        );

        IAsyncEnumerable<AgentResponseUpdate> response = chatClientAgent.RunStreamingAsync(prompt);
        await foreach(AgentResponseUpdate message in response) yield return message;
    }
}