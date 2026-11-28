using Microsoft.Extensions.AI;

public static class StructuredOutput
{
    public static async Task RunAsync(IChatClient chatClient)
    {
        Console.WriteLine("\n=== STRUCTURED OUTPUT EXAMPLE ===\n");
        string prompt = "Suggerisci solo tre mete di viaggio esotiche";
        Console.WriteLine($"[USER]: {prompt}\n");
        
        ChatResponse<List<Destination>> response = await chatClient.GetResponseAsync<List<Destination>>(prompt);

        if (response?.Result is not null)
        {
            foreach (Destination d in response.Result)
            {
                Console.WriteLine($"- {d.City}, {d.Country}");
            }
        }
    }
}

public record Destination(string City, string Country);
