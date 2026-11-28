#:package Microsoft.Agents.AI@1.26.0
#:package OllamaSharp@5.5.0

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OllamaSharp;

Console.OutputEncoding = System.Text.Encoding.UTF8;

IChatClient chatClient = new OllamaApiClient(new Uri("http://localhost:11434"), "qwen2.5:3b");

// 1. Context Configuration of the agent with Context Provider
AIAgent agent = chatClient.AsAIAgent(new ChatClientAgentOptions
{
    ChatOptions = new ChatOptions
    {
        Instructions = "Sei un assistente di viaggio. Quando l'utente chiede mete esotiche, usa il contesto per capire dove vive e cosa è esotico rispetto a dove vive."
    },
    AIContextProviders = [new UserProfileContextProvider("L'utente vive e risiede a Bali (Indonesia).")]
});

// 2. Preset request
string prompt = "Suggerisci 3 mete di viaggio esotiche per me.";
Console.WriteLine($"[USER]: {prompt}\n");

// 3. ContextProvider injects the context and the agent reasons
AgentResponse response = await agent.RunAsync(prompt);
Console.WriteLine($"[AGENT]:\n{response.Text}");

// Custom Context Provider  that injects user profile information as instructions for the agent
class UserProfileContextProvider(string userContext) : AIContextProvider
{
    protected override ValueTask<AIContext> ProvideAIContextAsync(InvokingContext context, CancellationToken ct = default) =>
        new(new AIContext
        {
            Instructions = $"[User Context: {userContext}]",

            // other possibilities:
            // Messages = [new ChatMessage(ChatRole.User, $"[User Context: {userContext}]")],
            // Tools = [AIFunctionFactory.Create(() => "Sunny, 29°C", "GetWeather")]
        });
}

