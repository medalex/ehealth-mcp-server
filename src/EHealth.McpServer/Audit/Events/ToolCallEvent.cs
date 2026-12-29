using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace EHealth.McpServer.Audit.Events;

// tool_call: the agent has called a tool. Step: the number of the call in the review, from 1. RequestId: the id of
// the MCP request (JSON-RPC) that carried the call, so that the call can be matched with what the agent runtime
// recorded of it. Arguments: as the agent gave them.
public sealed record ToolCallEvent(int Step,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? RequestId,
    string Tool, JsonObject? Arguments) : AuditEvent(AuditEventType.ToolCall)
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
