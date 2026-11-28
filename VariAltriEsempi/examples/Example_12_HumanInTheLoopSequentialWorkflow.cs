using System.Diagnostics;
using AgentFrameworkSamples.Services;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;

namespace AgentFrameworkSamples.Examples;

/// <summary>
/// This sample defines a sequential workflow comprised of two agents: a travel advisor agent and a purchasing agent.
/// The purchasing agent uses a `purchase` tool which requires approval by a human-in-the-loop (HITL).
/// Wrapping a tool in the ApprovalRequiredAIFunction raises a RequestInfoEvent before the tool is called.
/// The workflow pauses, waiting for confirmation. Its execution can be resumed by sending a response to the RequestInfoEvent.
/// If approval is denied, the workflow ends prematurely. This is a DAG-style workflow (Directed Acyclical Graph).
/// The flow can only proceed forwards from start to finish. Of course you could always execute a new run of the workflow.
/// The TurnToken is sent to an AIAgent-based executor to request a response to accumulated ChatMessage.
/// See: https://learn.microsoft.com/en-us/agent-framework/workflows/orchestrations/sequential?pivots=programming-language-csharp#sequential-orchestration-with-human-in-the-loop
/// </summary>
internal class Example_12_HumanInTheLoopSequentialWorkflow(IClientFactory factory) : IExample
{
    public string SamplePrompt => "Find and purchase one ticket for a flight from Rome to Zanzibar, one-way only, on December 12th of this year.";
    public async IAsyncEnumerable<object> SendAsync(string prompt)
    {
        using IChatClient chatClient = factory.CreateChatClient();

        ApprovalRequiredAIFunction tool = CreatePurchasingToolWithApprovalRequired();
        AIAgent travelAgent = CreateTravelAgent(chatClient);
        AIAgent bookingAgent = CreateBookingAgent(chatClient, tool);

        ActivitySource workflowSource = new("Experimental.Microsoft.Extensions.AI");
        SequentialWorkflowBuilder builder = AgentWorkflowBuilder
            .CreateSequentialBuilderWith(travelAgent, bookingAgent);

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

                    await run.SendResponseAsync(
                        requestEvent.Request.CreateResponse(
                            approvalRequest.CreateResponse(approved: approved)));
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.DarkRed;
                    Console.WriteLine("DENIED. ABORTING...");
                    Console.ResetColor();

                    break;
                }
            }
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
            """);

    private AIAgent CreateBookingAgent(IChatClient chatClient, ApprovalRequiredAIFunction tool) =>
        chatClient.AsAIAgent(
            name: "booking",
            instructions: """
                Your act as a reservation and payment gateway. You will receive details about a trip and
                you will have to purchase tickets for transportation and reserve accomodations.
                Use the `purchase` tool for this. For each purchase, you will have to provide a monetary amount, currency (3 capital letters) and description.
                This is just a demo: no actual transaction will take place. That's why the tool requires those simplistic values.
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