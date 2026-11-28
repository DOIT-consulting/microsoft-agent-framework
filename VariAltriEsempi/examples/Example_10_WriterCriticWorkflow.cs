using System.Diagnostics;
using AgentFrameworkSamples.Services;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;

namespace AgentFrameworkSamples.Examples;

/// <summary>
/// This sample demonstrates an iterative refinement workflow between Writer and Critic agents.
/// The workflow implements a content creation and review loop that:
/// 1. Writer guesses a number in a given range
/// 2. Critic checks if the guess is correct
/// 3. If it's correct or the maximum number of retries have been reached: Summary executor presents the final content
/// 4. If it's incorrect: Writer revises based on previous wrong guesses
/// </summary>
internal class Example_10_WriterCriticWorkflow(IClientFactory factory) : IExample
{
    public string SamplePrompt => "Guess a number between *min* and *max*";
    public async IAsyncEnumerable<object> SendAsync(string prompt)
    {
        using IChatClient chatClient = factory.CreateChatClient();

        // Executors can be constructed from lambda functions like in this case
        // or from classes inheriting Executor (see example 11)
        // or from bare AIAgent(s) (see example 12)
        FunctionExecutor<WorkflowContext, WorkflowContext> writer = CreateWriter(chatClient);
        FunctionExecutor<WorkflowContext, WorkflowContext> critic = CreateCritic(chatClient);
        FunctionExecutor<WorkflowContext, string> summary = CreateSummary();
        ActivitySource workflowSource = new("Experimental.Microsoft.Extensions.AI");
        WorkflowBuilder builder = new WorkflowBuilder(writer)
            .AddEdge(writer, critic)
            .AddSwitch(critic, sw => sw
                .AddCase<WorkflowContext>(ctx => ctx is null || ctx.Approved || ctx.Iteration > 3, summary)
                .AddCase<WorkflowContext>(ctx => ctx?.Approved == false, writer))
            .WithOutputFrom(summary)
            .WithOpenTelemetry(configure: a => a.EnableSensitiveData = false, activitySource: workflowSource);

        Workflow workflow = builder.Build();

        // Visualize a workflow by saving it as a mermaid string
        // string mermaid = workflow.ToMermaidString();
        WorkflowContext input = new()
        {
            Approved = false,
            CorrectNumber = 4,
            Min = 1,
            Max = 5
        };

        StreamingRun run = await InProcessExecution.RunStreamingAsync(workflow, input);
        await foreach (WorkflowEvent workflowEvent in run.WatchStreamAsync()) yield return workflowEvent;
    }

    private FunctionExecutor<WorkflowContext, WorkflowContext> CreateWriter(IChatClient chatClient) =>
         new(
            "Writer",
            async (workflowContext, context, cancellationToken) =>
            {
                string wrongGuesses = workflowContext.WrongGuesses.Any() ? $"Previous wrong guesses were: {string.Join(",", workflowContext.WrongGuesses)}" : "";
                ChatResponse<int> response = await chatClient.GetResponseAsync<int>($"Generate a number beteen {workflowContext.Min} (inclusive) and {workflowContext.Max} (inclusive). Just output the number. {wrongGuesses}");
                workflowContext.Guess = response.Result;
                workflowContext.Iteration += 1;
                return workflowContext;
            });

    private FunctionExecutor<WorkflowContext, WorkflowContext> CreateCritic(IChatClient chatClient) =>
        new(
          "Critic",
          async (workflowContext, context, cancellationToken) =>
          {
              ChatResponse<bool> response = await chatClient.GetResponseAsync<bool>($"If {workflowContext.Guess} is equal to {workflowContext.CorrectNumber} output true, otherwise false.");
              workflowContext.Approved = response.Result;
              if (!workflowContext.Approved)
              {
                  workflowContext.WrongGuesses.Add(workflowContext.Guess);
              }

              return workflowContext;
          });
    
    private FunctionExecutor<WorkflowContext, string> CreateSummary() =>
        new(
          "Summary",
          async (workflowContext, context, cancellationToken) =>
          {
              return workflowContext.Approved ?
                $"The guess {workflowContext.Guess} was right" :
                $"Could not guess the correct number after {workflowContext.Iteration} iterations";
          });

    internal sealed class WorkflowContext
    {
        public bool Approved { get; set; } = false;
        public int Min { get; set; } = -1;
        public int Max { get; set; } = -1;
        public int Guess { get; set; } = -1;
        public List<int> WrongGuesses { get; set; } = new();
        public int CorrectNumber { get; set; }
        public int Iteration { get; set; }
    }
}