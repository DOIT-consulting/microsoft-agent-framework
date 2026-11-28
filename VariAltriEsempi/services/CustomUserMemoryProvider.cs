using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

internal class CustomUserMemoryProvider : AIContextProvider
{
    private string userId = string.Empty;
    private List<string> memory = new();
    private readonly string summarizeInstructions;
    private readonly IChatClient chatClient;

    public CustomUserMemoryProvider(
        string userId,
        string[] initialMemory,
        string summarizeInstructions,
        IChatClient chatClient)
    {
        this.userId = userId;
        this.chatClient = chatClient;
        this.summarizeInstructions = summarizeInstructions;
        memory.AddRange(initialMemory);
    }

    /// <summary>
    /// Retrieve memory about this user
    /// This is called BEFORE a request is made to the LLM
    /// </summary>
    protected override ValueTask<AIContext> ProvideAIContextAsync(InvokingContext context, CancellationToken cancellationToken = default)
    {
        // TODO: in a real world scenario we would be querying the database or an API
        // to retrieve the memory saved for the current userId
        AIContext aiContext = new()
        {
            Messages = [ new ChatMessage(ChatRole.User, $"Use this memory: {string.Join("; ", memory)}" ) ]
        };

        return new ValueTask<AIContext>(aiContext);
    }

    /// <summary>
    /// Persist memory about this user
    /// This is called AFTER a request is made to the LLM
    /// </summary>
    protected override async ValueTask StoreAIContextAsync(
        InvokedContext context,
        CancellationToken cancellationToken = default)
    {
        ChatMessage? chatMessage = context.ResponseMessages?.FirstOrDefault();
        if (chatMessage is null)
        {
            return;
        }

        ChatClientAgent agent = chatClient.AsAIAgent(summarizeInstructions);

        AgentResponse response = await agent.RunAsync(chatMessage.Text);
        memory.Add(response.Text);
    }
}