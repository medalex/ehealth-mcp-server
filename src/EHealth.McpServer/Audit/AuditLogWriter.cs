using System.Diagnostics;
using System.Text.Json;
using EHealth.McpServer.Audit.Events;
using Microsoft.Extensions.Logging;

namespace EHealth.McpServer.Audit;

// Writes the audit log of one review: every tool call of the agent, every HTTP request of the server to MFSSIA and to the
// sources, and what the tools answered, each with the evidence of what was actually received. One JSON object per
// line (NDJSON), appended to a file as it happens, in the event format of ehealth-review-agent: start, tool_call,
// http, tool_result, and done when the review signal is submitted (with the signal and every step), so that the
// evaluation reads it the same way. The events are in Events/. Every event has type, t (seconds since the start)
// and summary.
// The log is written by the server, not by the agent: the agent cannot change what it says was received.
// The service log (stderr) gets only the summary (tools, states, counts, times), never patient data.
public sealed class AuditLogWriter(string? path, JsonSerializerOptions json, ILogger<AuditLogWriter> logger)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    public double Seconds => Math.Round(_clock.Elapsed.TotalSeconds, 1);

    public async Task WriteAsync(AuditEvent ev, CancellationToken ct = default)
    {
        var line = JsonSerializer.Serialize(ev with { T = Seconds }, ev.GetType(), json);
        logger.LogInformation("{Summary}", ev.Summary);
        if (path is null) return;

        await _gate.WaitAsync(ct);
        try
        {
            await File.AppendAllTextAsync(path, line + "\n", ct);
        }
        finally
        {
            _gate.Release();
        }
    }
}
