using AgentFrameworkSamples.Services;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace AgentFrameworkSamples.Examples;

/// <summary>
/// Creates a AgentHarness from a LLM and equips it with predefined tools, such as the HostedWebSearchTool.
/// The HostedWebSearchTool can require the LLM to enable the web search tool hosted server side by the LLM provider.
/// For the OpenAI provider, this requires the Responses endpoint, instead of the Chat endpoint.
/// If the provider doesn't support hosted web search, the harness can't provide this feature automatically.
/// In that case, set DisableWebSearch = true and register a web search tool in ChatOptions.Tools.
/// You can find a sample search tool here: https://github.com/richstokoe/AgentTools/blob/main/src/AgentTools/Tools/Web/WebSearchTools.cs
/// </summary>
internal class Example_14_AgentHarness(IClientFactory clientFactory) : IExample
{
    public string SamplePrompt => "What's the new capital of Equatorial Guinea?";
    public async IAsyncEnumerable<object> SendAsync(string prompt)
    {
        using IChatClient responsesClient = clientFactory.CreateResponsesClient();

        HarnessAgent harnessAgent = responsesClient.AsHarnessAgent(
            new HarnessAgentOptions
            {
                DisableWebSearch = false,
                ChatOptions = new ChatOptions
                {
                    Instructions = """
                    The user might ask you the latest facts about the world.
                    Since these facts might be more recent than your training data,
                    search the internet to improve the accuracy of your responses.
                    Keep responses short.
                    """
                }
            }
        );

        IAsyncEnumerable<AgentResponseUpdate> response = harnessAgent.RunStreamingAsync(prompt);
        await foreach(AgentResponseUpdate message in response) yield return message;
    }
}