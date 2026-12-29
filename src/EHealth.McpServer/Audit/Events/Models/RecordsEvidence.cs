using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace EHealth.McpServer.Audit.Events.Models;

// The evidence of one get_records call: what MFSSIA decided (its decision as it gave it, without the access token)
// and what the source answered, in full and in every condition. Never shown to the agent; written to the audit log,
// so that the evaluation can check the review signal against what was actually received (see GetRecordsTool).
//   HttpStatus  null: the source did not answer, or was not asked because access was refused
//   Error       only when the source id is unknown; nothing else is known then
public sealed record RecordsEvidence(
    [property: JsonPropertyName("source_id")] string SourceId,
    [property: JsonPropertyName("access")] JsonObject? Access,
    [property: JsonPropertyName("http_status")] int? HttpStatus,
    [property: JsonPropertyName("state")] string? State,
    [property: JsonPropertyName("reason")] string? Reason,
    [property: JsonPropertyName("patient_did")] JsonNode? PatientDid,
    [property: JsonPropertyName("records")] JsonArray Records,
    [property: JsonPropertyName("absence_statements")] JsonArray AbsenceStatements,
    [property: JsonPropertyName("error"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Error = null);
