using System.Text.Json.Serialization;

namespace EHealth.McpServer.Audit.Events;

// http: one request of the server to MFSSIA or to a source, with its HTTP status, or the error when no answer came.
// Ms: how long it took.
public sealed record HttpEvent(
    string Method,
    string Url,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Error,
    long Ms) : AuditEvent(AuditEventType.Http)
{
    // The path only: the query may name the patient.
    protected override string Describe()
    {
        var path = Uri.TryCreate(Url, UriKind.Absolute, out var uri) ? uri.GetLeftPart(UriPartial.Path) : Url;
        return Error is null
            ? $"{Method} {path} → {Status} ({Ms} ms)"
            : $"{Method} {path} → failed: {Error} ({Ms} ms)";
    }
}
