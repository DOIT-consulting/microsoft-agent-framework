using Microsoft.Extensions.AI;
using System.Text;
using System.Text.Json;

namespace Workflows.Models.WorkflowOutputs;

public abstract record BaseOutput(string ContentName)
{
    public DataContent ToDataContent()
    {
        string json = JsonSerializer.Serialize(this, GetType(), new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        return new DataContent(Encoding.UTF8.GetBytes(json), $"application/vnd.example.{ContentName}+json");
    }
}