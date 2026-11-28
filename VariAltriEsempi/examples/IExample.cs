namespace AgentFrameworkSamples.Examples;

internal interface IExample
{
    string SamplePrompt { get; }
    IAsyncEnumerable<object> SendAsync(string prompt);
}