# Microsoft Agent Framework Samples

Progetto console **.NET 10** con 17 esempi (da `Example_00` a `Example_16`) su Microsoft.Extensions.AI e Microsoft Agent Framework: prompt, tool, MCP, RAG, memoria, sessioni, workflow multi-agente, harness e code execution sandboxed.

![samples.gif](samples.gif)

## Come si usa

1. Imposta il provider in `appsettings.json`: `Providers:Selected` può essere `OpenAI` oppure `Ollama`, con relativi modelli di chat ed embedding (e la `ApiKey` per OpenAI).
2. In `Program.cs` indica quale esempio eseguire modificando la riga `await ExecuteAsync(example: N);`.
3. Avvia con `dotnet run`.

Ogni esempio implementa `IExample` (`examples/IExample.cs`): espone un `SamplePrompt` predefinito e un metodo `SendAsync` che restituisce uno stream di risultati, visualizzato in console. `Program.cs` registra con la dependency injection l'esempio scelto, cercando la classe il cui nome contiene `_NN_`, e configura anche OpenTelemetry.

## Struttura

- `examples/`: gli esempi numerati.
- `services/`: infrastruttura condivisa.
  - `IClientFactory`, `OpenAIClientFactory`, `OllamaAIClientFactory`: creano i client per i due provider.
  - `IVectorStoreProvider`: fornisce il vector store (con implementazione in RAM) agli esempi di RAG.
  - `CustomUserMemoryProvider`: context provider personalizzato usato nell'esempio 07.
- `data/input/sales.csv`: dati di vendita (regione, prodotto, unità, prezzo) usati dall'esempio 15.
- `data/output/`: cartella in cui l'esempio 15 scrive i risultati.

## Gli esempi

### Fondamenti
| # | Esempio | Cosa mostra |
|---|---|---|
| 00 | `BasicPrompting` | Un semplice prompt a un LLM con l'astrazione `IChatClient` ("Qual è la capitale d'Italia?"). |
| 01 | `ToolCalling` | Un agente dotato di un tool di addizione e delle istruzioni per usarlo. |
| 02 | `McpToolCalling` | Un agente con i tool di un server MCP pubblico (HotelsCasa) per cercare hotel, trasporti e attività. |

### Retrieval e RAG
| # | Esempio | Cosa mostra |
|---|---|---|
| 03 | `AgenticRetrieval` | Due tool di recupero dati (geocoding e voli vicini a una coordinata) che permettono al modello di rispondere con dati reali: "Quale aereo è più vicino a Roma?". |
| 04 | `TraditionalRag` | RAG classico: embedding dei testi, salvataggio nel vector store e `TextSearchProvider` che cerca **prima di ogni invocazione** e inietta i risultati nel prompt. |
| 05 | `AgenticRag` | Stessa base dell'esempio 04, ma la ricerca è esposta come tool, così è il modello a decidere se e quando cercare. |

### Memoria, skill e sessioni
| # | Esempio | Cosa mostra |
|---|---|---|
| 06 | `ChatHistory` | `ChatHistoryMemoryProvider`: i messaggi vengono salvati in un vector store e recuperati dinamicamente nei prompt successivi. |
| 07 | `UserMemory` | Un context provider personalizzato che ricorda le mete già suggerite per non riproporle. |
| 08 | `Skills` | Uno skill provider che fornisce contesto al modello (skill definite inline o caricate da file `.md` su disco). |
| 09 | `AgentSession` | Serializzazione di una sessione e ripresa successiva tramite deserializzazione. |

### Workflow multi-agente
| # | Esempio | Cosa mostra |
|---|---|---|
| 10 | `WriterCriticWorkflow` | Ciclo iterativo Writer/Critic: uno indovina un numero, l'altro verifica; si ripete finché è corretto o si esauriscono i tentativi. Mostra executor da lambda ed esportazione in Mermaid. |
| 11 | `RouterWorkflow` | Pattern router: un agente classifica la richiesta e la inoltra all'agente più adatto, permettendo di usare modelli diversi (economici o potenti) per ogni passo. |
| 12 | `HumanInTheLoopSequentialWorkflow` | Workflow sequenziale (consulente di viaggio, poi agente acquisti) in cui il tool `purchase` richiede approvazione umana; se negata, il workflow termina. |
| 13 | `HumanInTheLoopGroupChatWorkflow` | Stesso scenario in una **group chat**: un `CustomGroupChatManager` decide quale agente parla e con quali regole di terminazione. |

### Funzionalità avanzate
| # | Esempio | Cosa mostra |
|---|---|---|
| 14 | `AgentHarness` | Un harness preconfigurato con tool predefiniti, come la ricerca web hosted (`HostedWebSearchTool`). Con OpenAI richiede l'endpoint Responses. |
| 15 | `CodeAct` | Il modello scrive ed esegue codice in una sandbox (Hyperlight) per elaborare `sales.csv`: calcola il fatturato per regione con IVA (tramite tool `vat_rate`) e scrive il risultato in `/output/revenue_by_region.csv`. |
| 16 | `MXC` | Esecuzione sandboxed di un tool di diagnostica di rete (verifica se una porta TCP è raggiungibile), con validazione rigorosa dell'input e regole di rete restrittive. |
