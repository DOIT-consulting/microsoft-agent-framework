#!/usr/bin/env dotnet
#:package Microsoft.Agents.AI@1.28.0
#:package Microsoft.Agents.AI.Workflows@1.28.0
#:package OllamaSharp@5.5.2

using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using OllamaSharp;

Console.OutputEncoding = System.Text.Encoding.UTF8;

// 1. Initialize IChatClient using local Ollama
IChatClient chatClient = new OllamaApiClient(new Uri("http://localhost:11434"), "qwen2.5:3b");

// 2. Define first agent: DestinationFinder (AIAgent)
AIAgent destinationFinder = chatClient.AsAIAgent(
    name: "DestinationFinder",
    instructions: "You are a destination advisor. When asked for an exotic destination, always suggest Bali (Indonesia). Keep your response short.");

// 3. Define second agent: HotelFinder (AIAgent)
AIAgent hotelFinder = chatClient.AsAIAgent(
    name: "HotelFinder",
    instructions: "You are a hotel booking specialist. Given the destination recommended by DestinationFinder and the travel date (7/12), suggest a recommended hotel available on 7/12.");

// 4. Build the Sequential Workflow: DestinationFinder -> HotelFinder
Workflow workflow = AgentWorkflowBuilder
    .CreateSequentialBuilderWith(destinationFinder, hotelFinder)
    .Build();

// Optional: visualize the workflow graph via Mermaid
// Console.WriteLine(workflow.ToMermaidString());

// 5. Run the sequential workflow directly as an AIAgent
string prompt = "Meta esotica per il 17/12/2026?";
Console.WriteLine($"[USER]: {prompt}\n");

AIAgent agent = workflow.AsAIAgent(includeWorkflowOutputsInResponse: true);
AgentResponse response = await agent.RunAsync(prompt);

Console.WriteLine($"[AGENT]:\n{response.Text}");
