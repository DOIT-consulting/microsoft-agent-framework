using Microsoft.Agents.AI;

namespace MafDemo.Routing;

/// <summary>
/// Session owned by the router. Keeps one inner session per target agent and
/// remembers the current route so routing is "sticky" across turns.
/// </summary>
public sealed class RouterSession : AgentSession
{
    public AgenticRoute? Current { get; set; }

    public Dictionary<AgenticRoute, AgentSession> Inner { get; } = new();
}
