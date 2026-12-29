using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace EHealth.McpServer.Tools.Models;

// The answer of get_records to the agent (see GetRecordsTool). The records and absence statements are those of the
// source, as it returned them. In B and C2 only the records are given; in C1 and C3 also the state of the source,
// the reason and the absence statements. Fields that are not given are left out.
public sealed record RecordsResult(
    [property: JsonPropertyName("source_id")] string SourceId,
    [property: JsonPropertyName("patient_did"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonNode? PatientDid,
    [property: JsonPropertyName("records")] JsonArray Records,
    [property: JsonPropertyName("state"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? State,
    [property: JsonPropertyName("reason"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reason,
    [property: JsonPropertyName("absence_statements"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonArray? AbsenceStatements);
