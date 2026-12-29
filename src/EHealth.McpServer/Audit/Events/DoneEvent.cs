using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using EHealth.McpServer.Audit.Events.Models;

namespace EHealth.McpServer.Audit.Events;

// done: the agent has submitted the review signal; the review is over. The signal as the agent submitted it, and
// every step of the review in order. Seconds: since the start of the review, for the summary.
public sealed record DoneEvent(JsonObject Signal, IReadOnlyList<ReviewStep> Steps, [property: JsonIgnore] double Seconds)
    : AuditEvent(AuditEventType.Done)
{
    [JsonPropertyOrder(-1)]
    public bool Finished => true;

    protected override string Describe() =>
        $"done in {Seconds} s, {Steps.Count} tool calls: {string.Join(" + ", Signal["outcome"]?.AsArray().Select(x => x?.ToString()) ?? [])}";
}
