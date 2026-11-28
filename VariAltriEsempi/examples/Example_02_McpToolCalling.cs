using AgentFrameworkSamples.Services;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;

namespace AgentFrameworkSamples.Examples;

/// <summary>
/// Creates an agent from a LLM and equips it with the tools from the HotelsCasa MCP Server.
/// It's s publicly hosted MCP servers which provides info about hotels, tranporation and activities.
/// </summary>
internal class Example_02_McpToolsAndSkills(IClientFactory clientFactory) : IExample
{
    public string SamplePrompt => "Can you list the tools that are available to you? If you find one that's capable of searching hotels, give me one of the 4-star hotels in Prague.";
    public async IAsyncEnumerable<object> SendAsync(string prompt)
    {
        McpClient mcpClient = await CreateMcpClient();
        IList<McpClientTool> mcpTools = await mcpClient.ListToolsAsync();

        using IChatClient chatClient = clientFactory.CreateChatClient();
        ChatClientAgent chatClientAgent = chatClient.AsAIAgent(
            options: new ChatClientAgentOptions()
            {
                ChatOptions = new ChatOptions()
                {
                    Instructions = """
                        You are a travel advisor. Use the tools to get accurate informations.
                    """,
                    Tools = [..mcpTools]
                }
            }
        );

        IAsyncEnumerable<AgentResponseUpdate> response = chatClientAgent.RunStreamingAsync(prompt);
        await foreach(AgentResponseUpdate message in response) yield return message;
    }

    private async Task<McpClient> CreateMcpClient() =>
        await McpClient.CreateAsync(new HttpClientTransport(new()
        {
            Name = "HotelsCasa MCP Server - Info about flights, hotels, activities",
            Endpoint = new Uri("https://mcp.hotelscasa.com/mcp")
        }));
}