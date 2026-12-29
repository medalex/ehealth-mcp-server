namespace EHealth.McpServer.Audit.Events;

// error: a tool call failed because of the environment, not because of the agent: MFSSIA failed or refused the
// request, or the call did not finish in time (Timeout), or the agent cancelled it. It takes the place of the
// tool_result of the step. A run with an error event failed because of its environment; its signal, if any, is not
// a result of the review.
public sealed record ErrorEvent(int Step, string Tool, bool Timeout, string Error) : AuditEvent(AuditEventType.Error)
{
    protected override string Describe() => $"step {Step}: {Tool} failed" + (Timeout ? " (timeout)" : "") + $": {Error}";
}
