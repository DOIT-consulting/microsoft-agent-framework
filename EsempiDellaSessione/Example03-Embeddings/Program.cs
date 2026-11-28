#!/usr/bin/env dotnet
#:package Microsoft.Agents.AI@1.26.0
#:package Microsoft.Extensions.DataIngestion@10.1.1-preview.1.25612.2
#:package Microsoft.Extensions.DataIngestion.Markdig@10.5.0-preview.1.26213.4
#:package Microsoft.ML.Tokenizers.Data.Cl100kBase@3.0.0
#:package CommunityToolkit.VectorData.SqliteVec@1.0.3-preview
#:package OllamaSharp@5.5.0
#:include ./Part1.cs
#:include ./Part2.cs

// Part 1
await Part1.CreateAndStoreEmbeddingsAsync(
    documentsPath: "./CompanyDocuments/",
    embeddingModel: "nomic-embed-text",
    databasePath: "./Data/VectorStore.db");

// Part 2
await Part2.SemanticSearchAsync(
    userPrompt: "Suggest some exotic destinations.",
    embeddingModel: "nomic-embed-text",
    databasePath: "./Data/VectorStore.db",
    chatModel: "qwen3.5:9b");
