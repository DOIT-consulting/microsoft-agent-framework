using Microsoft.Extensions.AI;
using System.Text;
using System.Text.Json;

namespace AgentFrameworkSamples.Workflows.Models;

public record CompletionReport(ReservationDetails? ReservationDetails)
{
    public DataContent ToDataContent()
    {
        string json = JsonSerializer.Serialize(this);
        return new DataContent(Encoding.UTF8.GetBytes(json), "application/vnd.example.completion-report+json");
    }
}