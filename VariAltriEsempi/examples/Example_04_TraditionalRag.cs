using AgentFrameworkSamples.Services;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;

namespace AgentFrameworkSamples.Examples;

/// <summary>
/// Demonstrates the use of the IEmbeddingGenerator abstraction provided by Microsoft.Extensions.AI
/// Creates embeddings from text content and upserts them to a vector database.
/// The vector database is abstracted by classes in the Microsoft.Extensions.VectorData namespace.
/// The agent is equipped with the TextSearchProvider and it will perform a search in the vector database prior to every AI invocation and injects results as additional messages.
/// </summary>
internal class Example_04_TraditionalRag(IClientFactory clientFactory, IVectorStoreProvider vectorStoreProvider) : IExample
{
    public string SamplePrompt => "Can you suggest a few interesting dishes to eat while in Rome?";
    public async IAsyncEnumerable<object> SendAsync(string prompt)
    {
        using IChatClient chatClient = clientFactory.CreateChatClient();
        using IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator = clientFactory.CreateEmbeddingClient();

        // VectorStoreCollection is an abstraction from the Microsoft.Extensions.VectorData package
        // In this example, it hides the custom implementation of CustomVectorStoreCollection, which stores vectors in RAM
        VectorStoreCollection<string, Document> collection = vectorStoreProvider.Collection;

        await PopulateVectorDataStore(collection, embeddingGenerator);
        TextSearchProvider textSearchProvider = GetTextSearchProvider(collection);

        ChatClientAgent chatClientAgent = chatClient.AsAIAgent(
            options: new ChatClientAgentOptions
            {
                ChatOptions = new ChatOptions
                {
                    Instructions = """
                        You are a travel guide. You need to provide informations about touristic destinations.
                        Use the context information that was provided to you as the source of truth.
                        """
                },
                AIContextProviders = [textSearchProvider]
            });

        IAsyncEnumerable<AgentResponseUpdate> response = chatClientAgent.RunStreamingAsync(prompt);
        await foreach(AgentResponseUpdate message in response) yield return message;
    }

    private async Task PopulateVectorDataStore(
        VectorStoreCollection<string, Document> collection,
        IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator)
    {
        await collection.EnsureCollectionExistsAsync();
        foreach (string document in TravelGuideInfo)
        {
            await collection.UpsertAsync(new Document
            {
                Text = document,
                Embedding = await embeddingGenerator.GenerateVectorAsync(document),
                SourceName = "Europe travel guide"
            });
        }
    }

    private TextSearchProvider GetTextSearchProvider(VectorStoreCollection<string, Document> collection)
    {
        return new TextSearchProvider(
            async (text, cancellationToken) =>
                await collection
                    .SearchAsync(text, top: 1, cancellationToken: cancellationToken)
                    .Select(result => result.Record.ToSearchResult())
                    .ToListAsync(cancellationToken),
            new TextSearchProviderOptions
            {
                SearchTime = TextSearchProviderOptions.TextSearchBehavior.BeforeAIInvoke
            });
    }

    private string[] TravelGuideInfo => ["""
    # BARCELONA, SPAIN
    - Main Dishes:
      - Paella (Seafood or mixed rice dish cooked with saffron)
      - Tapas (Patatas bravas, croquetas, pan con tomate)
      - Churros con Chocolate
    - Fun Activities:
      - Watch the sunset from the Bunkers del Carmel overlooking the city
      - Relax at Barceloneta Beach or rent a bicycle along the promenade
      - Browse fresh local products at La Boqueria Market
    - Key Landmarks:
      - Basilica of the Sagrada Familia
      - Park Güell
      - Casa Batlló
    """,

    """
    # DUBLIN, IRELAND
    - Main Dishes:
      - Irish Stew (Tender lamb or beef with potatoes, onions, and carrots)
      - Coddle (Sausage, bacon, and potato broth)
      - Soda Bread served with creamy Irish butter
    - Fun Activities:
      - Experience live traditional Irish music in Temple Bar
      - Pour a pint of stout at the Guinness Storehouse Gravity Bar
      - Stroll around the green lawns of St Stephen's Green
    - Key Landmarks:
      - Guinness Storehouse
      - Trinity College & The Book of Kells
      - Dublin Castle
    """,

    """
    # ROME, ITALY
    - Main Dishes:
      - Carbonara (Pasta with guanciale, egg yolks, Pecorino Romano, black pepper)
      - Cacio e Pepe
      - Suppli (Fried rice balls filled with mozzarella)
    - Fun Activities:
      - Toss a coin into the Trevi Fountain to ensure your return
      - Stroll through Trastevere's lively cobblestone alleyways at sunset
      - Take a gelato-tasting walking tour
    - Key Landmarks:
      - Colosseum
      - Pantheon
      - St. Peter's Basilica & Vatican City
    """,

    """
    # BERLIN, GERMANY
    - Main Dishes:
      - Currywurst (Steamed, fried pork sausage topped with spiced ketchup curry)
      - Schnitzel
      - Berliner Pfannkuchen (Jam-filled pastries)
      - Fun Activities:
    - Rent a bike and ride through the massive Tiergarten park
      - Explore the street art and open-air galleries across the city
      - Experience the world-famous night life and electronic music culture
    - Key Landmarks:
      - Brandenburg Gate
      - East Side Gallery (Berlin Wall)
      - Reichstag Building
    """];
}