using Microsoft.Extensions.AI;
using System.Diagnostics.Metrics;

namespace MafDemo.Clients.DelegatingChatClients;

public sealed class TokenCounterChatClient : DelegatingChatClient
{
    public const string MeterName = "MafDemo";

    private static readonly Meter meter = new(MeterName);
    private static readonly Counter<long> tokens =
        meter.CreateCounter<long>("mafdemo.ai.tokens.total", unit: "{token}",
            description: "Cumulative input and output tokens used");

    public TokenCounterChatClient(IChatClient inner) : base(inner) { }

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var response = await base.GetResponseAsync(messages, options, cancellationToken);
        Record(response.Usage, response.ModelId ?? options?.ModelId);
        return response;
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var update in base.GetStreamingResponseAsync(messages, options, cancellationToken))
        {
            foreach (var content in update.Contents.OfType<UsageContent>())
                Record(content.Details, update.ModelId ?? options?.ModelId);

            yield return update;
        }
    }

    private static void Record(UsageDetails? usage, string? model)
    {
        if (usage is null) return;

        if (usage.InputTokenCount is long input)
            tokens.Add(input, new("gen_ai.token.type", "input"), new("gen_ai.request.model", model ?? "unknown"));

        if (usage.OutputTokenCount is long output)
            tokens.Add(output, new("gen_ai.token.type", "output"), new("gen_ai.request.model", model ?? "unknown"));
    }
}