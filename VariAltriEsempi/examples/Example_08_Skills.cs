using AgentFrameworkSamples.Services;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace AgentFrameworkSamples.Examples;

/// <summary>
/// Uses a skill provider to provide context to the model.
/// Skills can be loaded from disk or inlined, like in this example.
/// </summary>
internal class Example_08_Skills(IClientFactory clientFactory) : IExample
{
    public string SamplePrompt => "What documents should a traveller from Australia provide when entering a country in the EU?";
    public async IAsyncEnumerable<object> SendAsync(string prompt)
    {
        AgentSkillsProvider skillProvider = CreateSkillsProvider();

        using IChatClient chatClient = clientFactory.CreateChatClient();
        ChatClientAgent chatClientAgent = chatClient.AsAIAgent(
            options: new ChatClientAgentOptions()
            {
                ChatOptions = new ChatOptions()
                {
                    Instructions = """
                        You support the Home Affairs department. You should provide informations about migration laws.
                    """
                },
                AIContextProviders = [skillProvider]
            }
        );

        IAsyncEnumerable<AgentResponseUpdate> response = chatClientAgent.RunStreamingAsync(prompt);
        await foreach(AgentResponseUpdate message in response) yield return message;
    }

    private AgentSkillsProvider CreateSkillsProvider()
    {
        AgentInlineSkill skill = new(
            name: "entering-schengen-zone",
            description: "Documents a non-EU resident should produce to enter the schengen zone",
            instructions: """
                For a short visit (up to 90 days in any 180-day period), a non-EU resident should be ready to show:
                - A valid passport or other accepted travel document. For most travellers, it must have been issued within the past 10 years and remain valid for at least 3 months after the planned departure from Schengen.
                - A Schengen visa, if their nationality requires one. Visa-exempt travellers generally don’t need to produce a visa.
                - Documents supporting the purpose and arrangements for the visit, if asked—for example, hotel booking or host invitation, itinerary, conference or business documents, or onward/return travel details.
                - Proof of sufficient funds for the stay and return journey. This could include bank statements, cash, cards, or sponsorship documents.
                - Non-EU travellers are registered in the EU Entry/Exit System (EES), which records a facial image and fingerprints. Children under 12 are exempt from fingerprint collection.
                """);

        AgentSkillsProvider skillsProvider = new([skill], new AgentSkillsProviderOptions
        {
            DisableLoadSkillApproval = true
        });

        // Or, if you skills are saved on md files in a directory, use:
        // AgentSkillsProvider skillsProvider = new(Path.Combine(AppContext.BaseDirectory, "skills"));

        return skillsProvider;
    }
}