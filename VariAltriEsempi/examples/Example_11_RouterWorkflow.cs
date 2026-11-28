using System.Diagnostics;
using AgentFrameworkSamples.Services;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;

namespace AgentFrameworkSamples.Examples;

/// <summary>
/// This sample demonstrates a workflow using the router pattern.
/// The router agent receives the user prompt and it determines
/// which other agent, agent1 or agent2, is the best to provide a response.
/// Of course, the router pattern has to earn its keep. Alwasy measure costs, complexity and latency.
/// You can choose a different model for each step, so that you can optimize costs.
/// For instance, System-1 models like Jev and Laya are perfect to use in a routing agent.
/// When it detect a simple enough problem, then let it route the prompt to an agent
/// that uses a cheap chat model like Luna, otherwise route the prompt to an agent using a superior (but costly) model.
/// </summary>
internal class Example_11_RouterWorkflow(IClientFactory factory) : IExample
{
    public string SamplePrompt => "Recommend an airline to fly from Indonesia to Vietnam";
    public async IAsyncEnumerable<object> SendAsync(string prompt)
    {
        using IChatClient chatClient = factory.CreateChatClient();

        // Executors can be constructed from lambda functions (see example 10)
        // or from classes inheriting the Executor base class
        // like the CustomRouterExecutor and CustomAgentExecutor shown here
        // or from bare AIAgent(s) (see example 12)
        CustomRouterExecutor router = CreateRouterExecutor(chatClient);
        CustomAgentExecutor agent1FlightAdvisor = CreateFlightAdvisorAgentExecutor(chatClient);
        CustomAgentExecutor agent2HotelAdvisor = CreateHotelAdvisorAgentExecutor(chatClient);

        ActivitySource workflowSource = new("Experimental.Microsoft.Extensions.AI");
        WorkflowBuilder builder = new WorkflowBuilder(router)
            .AddEdge<RoutedRequest>(
                router,
                agent1FlightAdvisor,
                condition: request => request?.Route == Route.Flight)
            .AddEdge<RoutedRequest>(
                router,
                agent2HotelAdvisor,
                condition: request => request?.Route == Route.Hotel)
            .WithOpenTelemetry(configure: a => a.EnableSensitiveData = false, activitySource: workflowSource);

        Workflow workflow = builder.Build();

        string mermaid = workflow.ToMermaidString();

        StreamingRun run = await InProcessExecution.RunStreamingAsync(workflow, prompt);
        await foreach (WorkflowEvent workflowEvent in run.WatchStreamAsync()) yield return workflowEvent;
    }

    private CustomRouterExecutor CreateRouterExecutor(IChatClient chatClient) =>
        new(chatClient.AsAIAgent(
            options: new ChatClientAgentOptions
            {
                ChatOptions = new ChatOptions
                {
                    Instructions = """
                        You are a router agent in a workflow.
                        Choose exactly one route for the user's request.
                        Return only JSON with a Route property whose value is
                        either "Flight" or "Hotel"
                        """,
                    ResponseFormat = ChatResponseFormat.ForJsonSchema<RoutingDecision>()
                }
            }));

    private CustomAgentExecutor CreateFlightAdvisorAgentExecutor(IChatClient chatClient) =>
        new(chatClient.AsAIAgent(
            options: new ChatClientAgentOptions
            {
                Id = "FlightAdvisor",
                ChatOptions = new ChatOptions
                {
                    Instructions = """
                        Your are a flight advisor, you will recommend an airline to a user.
                        """
                }
            }));

    private CustomAgentExecutor CreateHotelAdvisorAgentExecutor(IChatClient chatClient) =>
        new(chatClient.AsAIAgent(
            options: new ChatClientAgentOptions
            {
                Id = "HotelAdvisor",
                ChatOptions = new ChatOptions
                {
                    Instructions = """
                        Your are a hotel advisor, you will recommend an hotel chain to a user.
                        """
                }
            }));

    internal sealed record RoutingDecision(Route Route);
    internal sealed record RoutedRequest(Route Route, string Prompt);

    internal enum Route
    {
        Flight = 1,
        Hotel = 2
    }


    internal sealed class CustomRouterExecutor : Executor
    {
        private readonly AIAgent routerAgent;

        public CustomRouterExecutor(AIAgent routerAgent)
            : base("RouterExecutor")
        {
            this.routerAgent = routerAgent;
        }

        protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder)
        {
            return protocolBuilder.ConfigureRoutes(routes =>
            routes.AddHandler<string, RoutedRequest>(HandleAsync));
        }

        [MessageHandler]
        private async ValueTask<RoutedRequest> HandleAsync(
            string input,
            IWorkflowContext context,
            CancellationToken cancellationToken = default)
        {
            AgentResponse<RoutingDecision> response = await routerAgent.RunAsync<RoutingDecision>(
                input,
                cancellationToken: cancellationToken);

            return new RoutedRequest(response.Result.Route, input);
        }
    }

    internal sealed class CustomAgentExecutor : Executor
    {
        private readonly AIAgent agent;

        public CustomAgentExecutor(AIAgent routerAgent)
            : base("AgentExecutor_" + routerAgent.Id)
        {
            this.agent = routerAgent;
        }

        protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder)
        {
            return protocolBuilder.ConfigureRoutes(routes =>
            routes.AddHandler<RoutedRequest, string>(HandleAsync));
        }

        [MessageHandler]
        private async ValueTask<string> HandleAsync(
            RoutedRequest input,
            IWorkflowContext context,
            CancellationToken cancellationToken = default)
        {
            AgentResponse response = await agent.RunAsync(
                input.Prompt,
                cancellationToken: cancellationToken);

            return response.Text;
        }
    }
}