using EHealth.McpServer.Audit.Events.Models;

namespace EHealth.McpServer.Tools.Models;

// The answer of get_records: the JSON, and the PDFs of the document records in it. In the tool result the JSON
// comes first as text, then each PDF as a document block (base64, application/pdf) titled with its record id, so
// that the agent reads the document whole and cites it by that id like any record. Evidence: what MFSSIA and
// the source gave, for the log only (see GetRecordsTool).
// Result: RecordsResult, or ToolError when the source id is unknown.
public sealed record RecordsAnswer(object Result, IReadOnlyList<RecordDocument> Documents, RecordsEvidence Evidence);
