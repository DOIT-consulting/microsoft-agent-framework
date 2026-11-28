using AgentFrameworkSamples.Services;
using HyperlightSandbox.Api;
using HyperlightSandbox.Extensions.AI;
using HyperlightSandbox.Guest.Python;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace AgentFrameworkSamples.Examples;

/// <summary>
/// </summary>
internal class Example_15_CodeAct(IClientFactory clientFactory) : IExample
{
    public string SamplePrompt => "From sales.csv, compute revenue per region including VAT (use the vat_rate tool), sorted descending, and also write the table to /output/revenue_by_region.csv.";
    public async IAsyncEnumerable<object> SendAsync(string prompt)
    {
        using IChatClient chatClient = clientFactory.CreateChatClient();

        // Here we are using hyperlight but we could use Local CodeAct
        using CodeExecutionTool codeTool = new(
            new SandboxBuilder()
                .WithPythonModule()
                .WithInputDir(Path.GetFullPath("./data/input"))
                .WithOutputDir(Path.GetFullPath("./data/output"))
                .WithFilesystemLimits("20Mi", "100Mi", 50));

        codeTool.RegisterTool<VatArgs, double>("vat_rate",
            a => a.region switch { "North" => 0.22, "South" => 0.10, _ => 0.20 });

        AIFunction executeCode = codeTool.AsAIFunction(
            description: "Run Python (stdlib only) in a sandbox. Data: /input (read-only). "
                       + "Save result files to /output/<name>. call_tool('vat_rate', region=...) is available. "
                       + "End with print(...) of a summary.");

        AIAgent agent = chatClient.AsAIAgent(
            instructions: "Solve data tasks by writing Python and calling execute_code.",
            tools: [executeCode]);

        IAsyncEnumerable<AgentResponseUpdate> response = agent.RunStreamingAsync(prompt);
        await foreach (AgentResponseUpdate message in response) yield return message;
    }

    record VatArgs(string region);
}