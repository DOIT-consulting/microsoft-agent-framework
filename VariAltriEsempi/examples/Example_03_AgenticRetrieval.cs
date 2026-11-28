using System.Globalization;
using AgentFrameworkSamples.Services;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace AgentFrameworkSamples.Examples;

/// <summary>
/// Registers two data-fecthing tools to provide accurate results about geocoding and flights near a coordinate set.
/// </summary>
internal class Example_03_AgenticRetrieval(IClientFactory clientFactory) : IExample
{
    public string SamplePrompt => "What plane is closest to Rome right now?";
    public async IAsyncEnumerable<object> SendAsync(string prompt)
    {
        using IChatClient chatClient = clientFactory.CreateChatClient();
        AITool geocodeTool = AIFunctionFactory.Create(
            GeocodeAsync,
            name: "geocode",
            description: "Provide a location name, such as a city, to get its geographical information in json format, which will include the latitude and longitude.");

        AITool findPlaneTool = AIFunctionFactory.Create(
            FindPlaneAsync,
            name: "find_plane",
            description: "Provide latitude and longitude to get the closest plane to that point.");

        ChatClientAgent chatClientAgent = chatClient.AsAIAgent(
            instructions: """
                You are an air traffic assistant. The user might ask you to get the clostest flight to a location.
                - If you need to resolve a location name to a set of coordinates, use the `geocode` tool;
                - If you need to get the flight info from a set of coordinates, use the `find_plane` tool.
            """,
            tools: [geocodeTool, findPlaneTool]
        );

        IAsyncEnumerable<AgentResponseUpdate> response = chatClientAgent.RunStreamingAsync(prompt);
        await foreach(AgentResponseUpdate message in response) yield return message;
    }

    private async Task<string> GeocodeAsync(string location)
    {
        if (string.IsNullOrEmpty(location))
        {
            throw new InvalidOperationException("The location cannot be empty");    
        }

        using HttpClient client = new()
        {
            DefaultRequestHeaders = { { "User-Agent", "AgentFrameworkExamples" } }
        };

        string url = $"https://nominatim.openstreetmap.org/search?q={Uri.EscapeDataString(location)}&format=json&limit=1";
        string result = await client.GetStringAsync(url);
        return result;
    }

    private async Task<string> FindPlaneAsync(float latitude, float longitude)
    {
        using HttpClient client = new()
        {
            DefaultRequestHeaders = { { "User-Agent", "AgentFrameworkExamples" } }
        };

        string url = string.Create(CultureInfo.InvariantCulture, $"https://api.adsb.lol/v2/closest/{latitude}/{longitude}/250");
        string result = await client.GetStringAsync(url);
        return result;
    }
}