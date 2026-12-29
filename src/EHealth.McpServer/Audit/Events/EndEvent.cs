namespace EHealth.McpServer.Audit.Events;

// end: the server stops, at the end of every run, whether the agent submitted a signal or not (it stopped, failed or
// was stopped before). SignalSubmitted: whether a done event was written. Steps: the tool calls of the run.
// The last event of a run; a log without it ends because the server was killed.
public sealed record EndEvent(bool SignalSubmitted, int Steps) : AuditEvent(AuditEventType.End)
{
    protected override string Describe() =>
        SignalSubmitted ? $"end: signal submitted, {Steps} tool calls" : $"end: no signal submitted, {Steps} tool calls";
}
