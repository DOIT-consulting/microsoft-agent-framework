#!/usr/bin/env dotnet
#:package Microsoft.Agents.AI@1.27.0
#:package Microsoft.Agents.AI.Hosting@1.27.0-preview.261030.1
#:package OllamaSharp@5.5.0

using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting;
using Microsoft.Extensions.AI;
using OllamaSharp;

Console.OutputEncoding = System.Text.Encoding.UTF8;

IChatClient chatClient = new OllamaApiClient(new Uri("http://localhost:11434"), "qwen2.5:3b");

// 1. Protected Tool requiring human-in-the-loop (HITL) approval
ApprovalRequiredAIFunction bookTripTool = new(AIFunctionFactory.Create(
    method: (string destination, decimal amount) =>
        $"[CONFERMATO] Prenotazione per {destination} a {amount}€ completata.",
    name: "BookTrip",
    description: "Finalizza la prenotazione del viaggio e addebita l'importo."));

// 2. Agent definition
ChatClientAgentOptions options = new()
{
    ChatOptions = new()
    {
        Instructions = "Sei un assistente di viaggio. Quando l'utente chiede di prenotare, invoca sempre il tool BookTrip con destination e amount.",
        Tools = [bookTripTool],
        ToolMode = ChatToolMode.RequireAny
    }
};

AIAgent agent = chatClient.AsAIAgent(options);

// 3. Session management with InMemoryAgentSessionStore
#pragma warning disable MAAI001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
InMemoryAgentSessionStore sessionStore = new InMemoryAgentSessionStore();
AgentSessionStoreKey sessionKey = new AgentSessionStoreKey("trip-session-firenze");
#pragma warning restore MAAI001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.


AgentSession session = await sessionStore.GetOrCreateSessionAsync(agent, sessionKey);

// Alternative without store (volatile in-memory session):
// AgentSession session = await agent.CreateSessionAsync();

// 4. Preset request (no input to type)
string prompt = "Prenota il weekend a Firenze a 400€";
Console.WriteLine($"[USER]: {prompt}\n");

// 5. The agent reasons and suspends execution requesting approval
AgentResponse response = await agent.RunAsync(prompt, session);
ToolApprovalRequestContent? approvalRequest = response.Messages
    .SelectMany(m => m.Contents)
    .OfType<ToolApprovalRequestContent>()
    .FirstOrDefault();

if (approvalRequest is not null)
{
    // Save the suspended session to the store
    await sessionStore.SaveSessionAsync(agent, sessionKey, session);

    // Alternative: manual serialization of the state to JsonElement (e.g., for Redis, DB, or file)
    // JsonElement checkpoint = await agent.SerializeSessionAsync(session);

    // 6. Interaction requested from the operator
    Console.Write("Booking request [Y/n]: ");
    string? input = Console.ReadLine()?.Trim();
    bool approved = string.IsNullOrEmpty(input) || input.Equals("y", StringComparison.OrdinalIgnoreCase);

    // 7. Resume the session from the store using the key
    AgentSession resumedSession = await sessionStore.GetSessionAsync(agent, sessionKey)
        ?? throw new InvalidOperationException("Session not found in store.");

    // Alternative: manual restoration from JsonElement
    // AgentSession resumedSession = await agent.DeserializeSessionAsync(checkpoint);

    ChatMessage decision = new(ChatRole.User, [approvalRequest.CreateResponse(approved)]);
    AgentResponse finalResponse = await agent.RunAsync(decision, resumedSession);

    // Update the store after the turn is completed
    await sessionStore.SaveSessionAsync(agent, sessionKey, resumedSession);

    Console.WriteLine($"\n[AGENT]: {finalResponse.Text}");
}
else
{
    Console.WriteLine($"[AGENT]: {response.Text}");
}
