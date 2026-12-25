using Domain.Exceptions;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace Infrastructure.Services.Agent;

public interface IAgentResponder
{
    bool IsAvailable { get; }
    Task<(string Reply, string State)> ReplyAsync(string message, string? state, CancellationToken ct);
}

// A missing provider disables generation only. History and editing stay available.
public sealed class AgentResponder(ILogger<AgentResponder> logger, AIAgent? agent = null) : IAgentResponder
{
    public bool IsAvailable => agent != null;

    internal static DomainException Unavailable() =>
        new("ИИ-помощник сейчас недоступен. История диалогов сохранена.", "AGENT_UNAVAILABLE", 503);

    public async Task<(string Reply, string State)> ReplyAsync(string message, string? state, CancellationToken ct)
    {
        if (agent == null) throw Unavailable();

        try
        {
            var options = JsonSerializerOptions.Web;
            var session = string.IsNullOrWhiteSpace(state)
                ? await agent.CreateSessionAsync(ct)
                : await agent.DeserializeSessionAsync(JsonSerializer.Deserialize<JsonElement>(state, options),
                    jsonSerializerOptions: options, cancellationToken: ct);
            var response = await agent.RunAsync(message, session, cancellationToken: ct);
            var serialized = await agent.SerializeSessionAsync(session, options, ct);
            return (response.Text, serialized.GetRawText());
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Failed to generate an assistant response");
            throw Unavailable();
        }
    }
}
