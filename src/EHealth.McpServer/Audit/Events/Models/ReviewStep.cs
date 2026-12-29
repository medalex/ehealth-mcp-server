namespace EHealth.McpServer.Audit.Events.Models;

// One step of a review: a tool call, its arguments and result as JSON text, and for get_records its evidence.
public sealed record ReviewStep(string Tool, string? Arguments, string Result, RecordsEvidence? Evidence);
