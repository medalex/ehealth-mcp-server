using System.Text.Json.Serialization;

namespace EHealth.McpServer.Audit.Events.Models;

// What became of a submit_signal call (see SubmitSignalTool), with the idempotency key it carried.
public sealed record SignalSubmission(
    [property: JsonPropertyName("idempotency_key")] string IdempotencyKey,
    [property: JsonPropertyName("outcome")] SubmissionOutcome Outcome);
