using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using System.Diagnostics;
using Workflows.Models.WorkflowOutputs;

namespace MafDemo.Workflows;

public static class RejectWorkflow
{
    public static Workflow Create(
        IConfiguration configuration,
        IChatClient chatClient)
    {
        Executor chatForwardingExecutor = new ChatForwardingExecutor("ChatForwardingExecutor");
        Executor failureResponder = new FailureResponder(chatClient);


        ActivitySource workflowSource = new("MafDemo");
        Workflow workflow = new WorkflowBuilder(chatForwardingExecutor)
            .AddEdge(chatForwardingExecutor, failureResponder)
            .WithOutputFrom(failureResponder)
            .WithOpenTelemetry(activitySource: workflowSource)
            .Build();

        return workflow;
    }
}

[YieldsOutput(typeof(DataContent))]
internal partial class FailureResponder : Executor
{
    private readonly AIAgent agent;

    public FailureResponder(IChatClient chatClient)
        : base(nameof(FailureResponder))
    {
        agent = chatClient.AsAIAgent(
            instructions: """
            You just return an appropriate error message to the user's prompt.
            The action they asked could not be processed, so you just respond
            that you're sorry but that their action cannot be completed. Also
            provide some clue about why the request could not be fulfilled.
            Respond in the same language used by the user.
            """);
    }

    [MessageHandler]
    internal async ValueTask HandleAsync(
        List<ChatMessage> input,
        IWorkflowContext ctx,
        CancellationToken cancellationToken = default)
    {
        AgentResponse response = await agent.RunAsync(input.First().Text);
        FailedCompletionOutput failedCompletionOutput = new(response.Text);
        await ctx.YieldOutputAsync(failedCompletionOutput.ToDataContent());
    }
}
