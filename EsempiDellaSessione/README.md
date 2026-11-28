# Esempi della sessione

Raccolta di esempi progressivi su **Microsoft Agent Framework** (.NET) e **Microsoft.Extensions.AI**, pensati per essere mostrati in sequenza durante la sessione. Si parte da una semplice chiamata a un LLM e si arriva ad applicazioni complete con workflow multi-agente, approvazione umana e interfaccia React.

Il tema comune è un **assistente di viaggio**: suggerisce mete esotiche, calcola costi, prenota voli e hotel.

## Prerequisiti

- SDK .NET (la versione è fissata nel `global.json` nella cartella superiore).
- Per gli esempi 01-06: [Ollama](https://ollama.com) in esecuzione su `http://localhost:11434` con i modelli usati (`qwen2.5:3b`, `qwen3.5:9b`, `nomic-embed-text`).
- Per gli esempi 07 e 08: una chiave API OpenAI (oppure Ollama, nell'esempio 08), [.NET Aspire](https://learn.microsoft.com/dotnet/aspire/) e Node.js per il client React.

`Directory.Build.props` disabilita `PublishAot` per tutti i progetti, mentre `.vscode/launch.json` consente di avviare in debug il file C# corrente.

## Come eseguire gli esempi 01-06

Sono **file-based apps**: un solo `Program.cs` con le dipendenze dichiarate in testa tramite direttive `#:package` e `#:include`, senza file `.csproj`. Per eseguirli:

```
cd Example01-Reasoning
dotnet run Program.cs
```

## Indice

| Esempio | Argomento | Concetto chiave |
|---|---|---|
| [Example01-Reasoning](#example01-reasoning) | Chiamata base a un LLM | `IChatClient`, structured output |
| [Example02-ContextProvider](#example02-contextprovider) | Contesto utente | `AIContextProvider` |
| [Example03-Embeddings](#example03-embeddings) | Ricerca semantica (RAG) | Ingestion, vector store SQLite |
| [Example04-Tools](#example04-tools) | Function calling | `AIFunctionFactory`, MCP |
| [Example05-HumanInTheLoop](#example05-humanintheloop) | Approvazione umana | `ApprovalRequiredAIFunction`, sessioni |
| [Example06-SequentialWorkflow](#example06-sequentialworkflow) | Workflow sequenziale | `AgentWorkflowBuilder` |
| [Example07-SuperpowerApp-OpenAI](#example07-superpowerapp-openai) | App completa | Router, workflow a grafo, AG-UI, Aspire |
| [Example08-ReactAgUi](#example08-reactagui) | Variante con UI React | AG-UI, DevUI, OpenAI o Ollama |

---

## Example01-Reasoning

Il punto di partenza: si crea un `IChatClient` (astrazione di Microsoft.Extensions.AI) su Ollama con il modello `qwen2.5:3b` e si chiede di suggerire tre mete di viaggio esotiche.

- `Program.cs`: chiamata semplice con `GetResponseAsync`.
- `StructuredOutput.cs`: stessa richiesta, ma con risposta **tipizzata** (`GetResponseAsync<List<Destination>>`), che restituisce direttamente oggetti `Destination(City, Country)` invece di testo libero.

## Example02-ContextProvider

Introduce l'**agente** (`AIAgent`) e gli `AIContextProvider`. Un provider personalizzato (`UserProfileContextProvider`) inietta nelle istruzioni dell'agente il profilo dell'utente (qui: "vive a Bali"), così che il concetto di "meta esotica" venga valutato rispetto al luogo di residenza. Nei commenti sono indicate le alternative: iniettare messaggi o tool aggiuntivi.

## Example03-Embeddings

Ricerca semantica in due fasi, con modello di embedding `nomic-embed-text` e un database vettoriale SQLite (`sqlite-vec`).

- `Part1.cs`: **ingestion**. Legge i documenti Markdown, li divide in chunk per intestazione (max 1000 token, 100 di overlap), genera gli embedding e li salva in `Data/VectorStore.db`.
- `Part2.cs`: **ricerca**. Un agente (`qwen3.5:9b`) riceve un context provider di tipo text-search che recupera i chunk più simili alla domanda e li inserisce nel prompt; l'agente risponde usando solo le destinazioni presenti nei documenti aziendali.
- `Chunk.cs`: modello del record salvato nel vector store.
- `CompanyDocuments/`: 53 schede di città (Amsterdam, Bali, Kyoto, Zanzibar...) con sezioni su architettura, cultura, paesaggio e motivi per visitarle.
- `Data/VectorStore.db`: database già popolato.

## Example04-Tools

**Function calling**. Il metodo C# `CalculateTotal` (volo + camera + 25 € di commissione) viene esposto all'agente con `AIFunctionFactory.Create`. L'agente è istruito a usarlo per i calcoli, e poi la risposta testuale viene convertita in un record tipizzato `Money(Currency, Amount)`. Nei commenti è mostrato come ottenere tool da un **server MCP** (HTTP o stdio) usando `ModelContextProtocol`.

## Example05-HumanInTheLoop

Un tool "pericoloso" (`BookTrip`, che prenota e addebita) viene avvolto in `ApprovalRequiredAIFunction`: l'agente **sospende l'esecuzione** e restituisce una `ToolApprovalRequestContent`. La sessione viene salvata in un `InMemoryAgentSessionStore`, e dopo l'approvazione (o il rifiuto) dell'utente l'esecuzione riprende dallo stesso punto.

## Example06-SequentialWorkflow

Primo **workflow multi-agente**: due agenti (`DestinationFinder` e `HotelFinder`) concatenati con `AgentWorkflowBuilder.CreateSequentialBuilderWith`. L'output del primo (la destinazione) diventa l'input del secondo (l'hotel). Il workflow è poi esposto come un normale agente con `AsAIAgent`. È disponibile, in commento, la visualizzazione del grafo in formato Mermaid.

## Example07-SuperpowerApp-OpenAI

Applicazione completa di prenotazione viaggi, orchestrata con **.NET Aspire** (`Aspire/`), composta da un backend ASP.NET Core (`Server/`) e un client React/Vite (`Client/`). Usa OpenAI per chat ed embedding.

**Server**
- `Routing/`: un `RouterAgent` classifica la richiesta e la instrada verso un workflow (`AgenticRoute`: `TravelBooking` oppure `Reject` per le richieste fuori ambito).
- `Workflows/TravelBookingWorkflow.cs`: workflow a grafo con `TravelBookingCoordinator` come regista, `DestinationFinder` (ricerca semantica sul vector store), tre `FlightAndHotelFinder` in **fan-out** parallelo e `ReservationFulfiller`. Prevede due punti di **human-in-the-loop** tramite `RequestPort`: approvazione del viaggio proposto e conferma del checkout.
- `Workflows/RejectWorkflow.cs`: workflow breve che risponde con un rifiuto motivato.
- `Workflows/Models/`: comandi, risultati, richieste di approvazione e output del workflow.
- `Clients/`: factory del client OpenAI e `TokenCounterChatClient`, un `DelegatingChatClient` che conteggia i token consumati come metrica OpenTelemetry.
- Espone il protocollo **AG-UI** (eventi custom per i componenti UI), gli endpoint OpenAI Responses/Conversations e **DevUI**, con OpenTelemetry attivo.
- `Data/`: database SQLite dei viaggi (`travel.db`) e vector store con embedding `text-embedding-3-small`.

**Client**: interfaccia React 19 che dialoga con il server via AG-UI e mostra componenti dedicati (`ApproveTrip`, `ConfirmCheckout`, `SuccessfulCompletion`, `FailedCompletion`). In `public/cities/` ci sono le immagini delle città (crediti in `CREDITS.md`).

Per avviarlo: configurare la chiave API in `Server/appsettings.json` (o con user secrets), poi eseguire il progetto Aspire in `Aspire/`. Il client è raggiungibile sulla porta 5173.

## Example08-ReactAgUi

Evoluzione/variante di Example07, con la stessa struttura Aspire + Server + Client React. Differenze principali:

- il `RouterAgent` è più semplice: inoltra direttamente al workflow di prenotazione, senza distinzione tra rotte;
- il workflow usa un `DestinationAdvisor` al posto del `DestinationFinder`;
- sono disponibili sia `OpenAIClientFactory` sia `OllamaClientFactory` (selezionabile nel `Program.cs`), con vector store separati per `text-embedding-3-small` e `embeddinggemma`;
- ha un proprio `global.json` per fissare la versione dell'SDK.
