#!/usr/bin/env dotnet
#:package Microsoft.Extensions.AI@10.11.0
#:package OllamaSharp@5.5.0
#:include ./StructuredOutput.cs

using Microsoft.Extensions.AI;
using OllamaSharp;

Console.OutputEncoding = System.Text.Encoding.UTF8;

// 1. Inizializzazione dell'astrazione IChatClient
IChatClient chatClient = new OllamaApiClient(new Uri("http://localhost:11434"), "qwen2.5:3b");

// 2. Richiesta
string prompt = "Suggerisci 3 mete di viaggio esotiche indicando solo città e paese.";
Console.WriteLine($"[USER]: {prompt}\n");

// 3. Esecuzione del ragionamento tramite IChatClient
ChatResponse response = await chatClient.GetResponseAsync(prompt);
Console.WriteLine($"[AGENT]:\n{response.Text}");

// Esempio tipizzato con la stessa struttura (solo città e paese)
await StructuredOutput.RunAsync(chatClient);
