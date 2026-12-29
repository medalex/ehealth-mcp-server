using System.Text.Json.Serialization;

namespace EHealth.McpServer.Audit.Events;

// One event of the audit log (see AuditLogWriter). In the log it is one JSON object: type, t, summary, then the
// properties of the event.
public abstract record AuditEvent(
    [property: JsonPropertyOrder(-3)] AuditEventType Type)
{
    // Seconds since the start of the review; set by AuditLogWriter when it writes the event.
    [JsonPropertyOrder(-2)]
    public double T { get; init; }

    // One line for the service log as well: tools, states, counts and times, never patient data.
    [JsonPropertyOrder(-1)]
    public string Summary => Describe();

    protected abstract string Describe();
}
