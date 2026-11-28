using System.Diagnostics;
using AgentFrameworkSamples.Services;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;

namespace AgentFrameworkSamples.Examples;

/// <summary>
/// This sample defines a group chat workflow.
/// A CustomGroupChatManager decides which agent to run. It passes the whole message history to that agent.
/// See: https://learn.microsoft.com/en-us/agent-framework/workflows/orchestrations/group-chat
/// </summary>
internal class Example_13_HumanInTheLoopGroupChatWorkflow(IClientFactory factory) : IExample
{
    public string SamplePrompt => "Find and purchase one ticket for a flight from Rome to Zanzibar, one-way only, on December 12th of this year.";
    public async IAsyncEnumerable<object> SendAsync(string prompt)
    {
        using IChatClient chatClient = factory.CreateChatClient();

        ApprovalRequiredAIFunction tool = CreatePurchasingToolWithApprovalRequired();
        AIAgent travelAgent = CreateTravelAgent(chatClient);
        AIAgent bookingAgent = CreateBookingAgent(chatClient, tool);

        ActivitySource workflowSource = new("Experimental.Microsoft.Extensions.AI");
        GroupChatWorkflowBuilder builder = AgentWorkflowBuilder
            .CreateGroupChatBuilderWith(agents =>
                new CustomGroupChatManager(agents, approverName: "Booking")
                {
                    MaximumIterationCount = 3000
                })
                .AddParticipants(travelAgent, bookingAgent);

        Workflow workflow = builder.Build();

        // If you wanted to visualize this workflow as a Mermaid chart
        // string mermaid = workflow.ToMermaidString();

        StreamingRun run = await InProcessExecution.RunStreamingAsync(workflow, prompt);

        // When using AIAgent-based executors, you need to send a TurnToken
        // See: https://learn.microsoft.com/en-us/agent-framework/workflows/orchestrations/sequential?pivots=programming-language-csharp#run-the-sequential-workflow
        await run.TrySendMessageAsync(new TurnToken(emitEvents: true));
        await foreach (WorkflowEvent workflowEvent in run.WatchStreamAsync())
        {
            yield return workflowEvent;

            if (workflowEvent is RequestInfoEvent requestEvent &&
                requestEvent.Request.TryGetDataAs(out ToolApprovalRequestContent? approvalRequest))
            {
                bool approved = RequireHumanApproval();
                if (approved)
                {
                    Console.ForegroundColor = ConsoleColor.DarkGreen;
                    Console.WriteLine("APPROVED. PROCEEDING...");
                    Console.ResetColor();
                    await Task.Delay(1000);
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.DarkRed;
                    Console.WriteLine("DENIED, RETRYING...");
                    Console.ResetColor();
                }

                await run.SendResponseAsync(
                        requestEvent.Request.CreateResponse(
                            approvalRequest.CreateResponse(approved: approved)));
            }
        }
    }

    public class CustomGroupChatManager : GroupChatManager
    {
        private readonly string approverName;
        private readonly IReadOnlyList<AIAgent> agents;

        public CustomGroupChatManager(IReadOnlyList<AIAgent> agents, string approverName)
            : base()
        {
            this.agents = agents;
            this.approverName = approverName;
        }

        protected override ValueTask<AIAgent> SelectNextAgentAsync(IReadOnlyList<ChatMessage> history, CancellationToken cancellationToken = default)
        {
            ChatMessage? chatMessage = history.LastOrDefault(msg => msg.Role == ChatRole.Assistant);
            if (chatMessage == null || "booking".Equals(chatMessage.AuthorName, StringComparison.CurrentCultureIgnoreCase))
            {
                return ValueTask.FromResult(agents.Single(a => "Travel".Equals(a.Name, StringComparison.CurrentCultureIgnoreCase)));
            }
            else
            {
                // Otherwise (meaning Travel just spoke), hand off to Booking.
                return ValueTask.FromResult(agents.Single(a => "booking".Equals(a.Name, StringComparison.CurrentCultureIgnoreCase)));
            }
        }

        // Override to add custom termination logic
        protected override ValueTask<bool> ShouldTerminateAsync(
            IReadOnlyList<ChatMessage> history,
            CancellationToken cancellationToken = default)
        {
            ChatMessage? last = history.LastOrDefault();
            bool shouldTerminate = false;
            if (approverName.Equals(last?.AuthorName, StringComparison.InvariantCultureIgnoreCase))
            {
                // Was the tool approved?
                ChatMessage? lastToolInvocation = history.LastOrDefault(msg => msg.Role == ChatRole.Tool && approverName.Equals(msg.AuthorName, StringComparison.InvariantCultureIgnoreCase));
                if (lastToolInvocation is not null && lastToolInvocation.Contents.FirstOrDefault() is FunctionResultContent func)
                {
                    if (func.Result?.ToString()?.Contains("reject", StringComparison.InvariantCultureIgnoreCase) == false)
                    {
                        shouldTerminate = true;
                    }
                }
            }

            return ValueTask.FromResult(shouldTerminate);
        }
    }

    private bool RequireHumanApproval()
    {
        Console.BackgroundColor = ConsoleColor.Yellow;
        Console.ForegroundColor = ConsoleColor.Black;
        Console.Write("REQUIRES HUMAN APPROVAL");
        Console.ResetColor();
        Console.Write(" Proceed with the purchase? [Y/n] ");
        string? humanResponse = Console.ReadLine();
        return string.IsNullOrEmpty(humanResponse) ||
            "Y".Equals(humanResponse, StringComparison.InvariantCultureIgnoreCase);
    }

    private AIAgent CreateTravelAgent(IChatClient chatClient) =>
        chatClient.AsAIAgent(
            name: "Travel",
            instructions: """
            You are a travel advisor. Users will ask you to provide suggestions for travel destinations.
            Since this is just a demo, just come up with details about prices for transportation and accomodation.
            You don't have to be accurate: just provide some realistic details as quickly as possible.
            If the user rejects the suggestion, just suggest another fictional flight to the same destination.

            CRITICAL: If the booking agent reports that a purchase was rejected or denied, it means the user wants a different option. You MUST immediately suggest a NEW, different fictional flight and a NEW price to the same destination. Do not apologize, just provide the new option.
            """);

    private AIAgent CreateBookingAgent(IChatClient chatClient, ApprovalRequiredAIFunction tool) =>
        chatClient.AsAIAgent(
            name: "booking",
            instructions: """
                Your act as a reservation and payment gateway. You will receive details about a trip and
                you will have to purchase tickets for transportation and reserve accomodations.
                Use the `purchase` tool for this. For each purchase, you will have to provide a monetary amount, currency (3 capital letters) and description.
                This is just a demo: no actual transaction will take place. That's why the tool requires those simplistic values.

                CRITICAL: If the purchase tool returns that the invocation was rejected, you must explicitly ask the Travel agent to provide an alternative flight and price. Do not give up and do not stop the conversation.
                """,
            tools: [tool]
        );

    private ApprovalRequiredAIFunction CreatePurchasingToolWithApprovalRequired() =>
        new(AIFunctionFactory.Create(
            name: "purchase",
            method: (decimal amount, string currency, string description) =>
            {
                // Fake a transaction, just for demo purposes
                const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
                string transactionId = new string(Enumerable.Range(0, 12)
                    .Select(_ => chars[Random.Shared.Next(chars.Length)])
                    .ToArray());

                return $"Paid {currency} {amount} (not for real :) for {description}. Transaction ID: {transactionId}";
            }
        ));
}