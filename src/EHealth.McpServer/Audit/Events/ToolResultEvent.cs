using System.Text.Json.Serialization;
using EHealth.McpServer.Audit.Events.Models;
using EHealth.McpServer.Tools.Models;

namespace EHealth.McpServer.Audit.Events;

// tool_result: what a tool answered the agent (Result: a class of Tools/Models), the record ids of the PDFs given
// with it (Documents), and, for get_records, the evidence: what MFSSIA and the source gave in full, never shown to
// the agent (see GetRecordsTool). For submit_signal, Submission: what became of the call and its idempotency key
// (accepted, replayed, conflict, already_submitted; see SubmitSignalTool); only the accepted call is followed by the
// done event.
public sealed record ToolResultEvent(int Step, string Tool, object Result, IReadOnlyList<string> Documents,
    RecordsEvidence? Evidence,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SignalSubmission? Submission = null)
    : AuditEvent(AuditEventType.ToolResult)
{
    // What the result is, without its content (the content may be patient data): the state, the counts, the error.
    protected override string Describe() => $"step {Step}: {Tool} → " + Submission?.Outcome switch
    {
        SubmissionOutcome.Accepted => "signal submitted",
        SubmissionOutcome.Replayed => "the same signal submitted again with the same idempotency key: the kept result answered",
        SubmissionOutcome.Conflict or SubmissionOutcome.AlreadySubmitted => $"error: {(Result as ToolError)?.Error}",
        _ => Describe(Result),
    };

    private string Describe(object result) => result switch
    {
        ToolError e => $"error: {e.Error}",
        SignalAccepted => "signal submitted",
        PolicyResult => "fields medication, facts, medication_classes, unit_conversions",
        RecordsResult r => Outline(r),
        _ => result.GetType().Name,
    };

    private string Outline(RecordsResult r)
    {
        var parts = new List<string>();
        if (r.State is not null) parts.Add($"state {r.State}");
        parts.Add($"{r.Records.Count} records");
        if (r.AbsenceStatements is { Count: > 0 } absence) parts.Add($"{absence.Count} absence statements");
        if (Documents.Count > 0) parts.Add($"{Documents.Count} PDFs");
        if (r.Reason is not null) parts.Add($"reason: {r.Reason}");
        return string.Join(", ", parts);
    }
}
