using System.Text.Json.Serialization;

namespace EHealth.McpServer.Audit.Events;

// The types of the events of the audit log (see AuditEvent), named in the log as in the event format of
// ehealth-review-agent.
[JsonConverter(typeof(JsonStringEnumConverter<AuditEventType>))]
public enum AuditEventType
{
    [JsonStringEnumMemberName("start")] Start,
    [JsonStringEnumMemberName("tool_call")] ToolCall,
    [JsonStringEnumMemberName("http")] Http,
    [JsonStringEnumMemberName("tool_result")] ToolResult,
    [JsonStringEnumMemberName("done")] Done,
    [JsonStringEnumMemberName("error")] Error,
    [JsonStringEnumMemberName("end")] End,
}
