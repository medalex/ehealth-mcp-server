using System.Text.Json.Nodes;
using EHealth.McpServer.Audit.Events.Models;

namespace EHealth.McpServer.Tools.Models;

// The answer of submit_signal. Result: what the agent is answered (SignalAccepted, the kept result of a repeated
// call, or ToolError). Signal: the review signal, only when this call has accepted it. Submission: what became of
// the call and its idempotency key, for the log; null when the call lacks a required argument.
public sealed record SubmitAnswer(object Result, JsonObject? Signal, SignalSubmission? Submission);
