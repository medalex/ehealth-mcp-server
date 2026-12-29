using System.Text.Json.Nodes;

namespace EHealth.McpServer.Audit.Events;

// tool_call: the agent has called a tool. Step: the number of the call in the review, from 1. Arguments: as the agent
// gave them.
public sealed record ToolCallEvent(int Step, string Tool, JsonObject? Arguments) : AuditEvent(AuditEventType.ToolCall)
{
    // What the call asks, without patient data: the medication or the source; nothing for the signal.
    protected override string Describe() => $"step {Step}: {Tool} " + Tool switch
    {
        "get_policy" => Text(Arguments?["medication"]) ?? "",
        "get_records" => Text(Arguments?["source_id"]) ?? "",
        _ => "",
    };

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue(out string? text) ? text : null;
}
