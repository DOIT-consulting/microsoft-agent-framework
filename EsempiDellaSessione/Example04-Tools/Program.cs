#:package Microsoft.Agents.AI@1.28.0
#:package OllamaSharp@5.5.2

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OllamaSharp;

IChatClient chatClient =
        new OllamaApiClient(
            uriString: "http://localhost:11434",
            defaultModel: "qwen3.5:9b");

decimal CalculateTotal(decimal flightCost, decimal roomCost)
{
    return flightCost + roomCost + 25.00m; // Commission fee
}

AITool calculateTotalTool = AIFunctionFactory.Create(
    method: CalculateTotal,
    name: "CalculateTotal",
    description: "Calculates the trip cost given the flight and room costs.");

/* Get tools from a MCP Server (http or stdio)
#:package ModelContextProtocol@2.4.0
McpClient mcpClient = await McpClient.CreateAsync(new HttpClientTransport(new()
        {
            Name = "HotelsCasa MCP Server - Info about flights, hotels, activities",
            Endpoint = new Uri("https://mcp.hotelscasa.com/mcp")
        }));
IList<McpClientTool> mcpTools = await mcpClient.ListToolsAsync();
*/

AIAgent agent = chatClient.AsAIAgent(
    new ChatClientAgentOptions
    {
        ChatOptions = new ChatOptions
        {
            Instructions = """
                You must use the `CalculateTotal` tool which contains the correct
                algorithm to perform the calculation. Pass the flight cost as the
                first parameter and the room cost as the second parameter.
                Respond succintly with just the amount and currency.
                """,
            Reasoning = new ReasoningOptions { Effort = ReasoningEffort.None },
            Tools = [calculateTotalTool, /* ..mcpTools*/],
            ToolMode = ChatToolMode.RequireAny
        }
    });

string prompt = "La camera costa 500 EUR e il volo costa 1000 EUR";
AgentResponse agentResponse = await agent.RunAsync(prompt);
Console.WriteLine(agentResponse.Text);

ChatResponse<Money> chatResponse = await chatClient.GetResponseAsync<Money>(agentResponse.Text);
Console.WriteLine(chatResponse.Result);

record Money(string Currency, decimal Amount);