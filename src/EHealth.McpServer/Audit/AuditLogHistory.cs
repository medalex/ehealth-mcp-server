using System.Text.Json;
using System.Text.Json.Nodes;
using EHealth.McpServer.Audit.Events.Models;
using EHealth.McpServer.Tools.Models;

namespace EHealth.McpServer.Audit;

// What an audit log already holds when the server starts again for the same review: the steps of the review (every
// tool call with its result, or its error), the last step number used, and whether the done event was written. With
// it a restarted server numbers its steps on, and writes the done event with every step of the review. A line that
// is not JSON (the last line of a server that was killed while writing) is left out.
public sealed record AuditLogHistory(IReadOnlyList<ReviewStep> Steps, int LastStep, bool Done)
{
    public static readonly AuditLogHistory Empty = new([], 0, false);

    public static AuditLogHistory Read(string? path, JsonSerializerOptions json)
    {
        if (path is null || !File.Exists(path)) return Empty;
        var calls = new Dictionary<int, (string Tool, string? Arguments)>();
        var steps = new List<ReviewStep>();
        var lastStep = 0;
        var done = false;
        foreach (var line in File.ReadLines(path))
        {
            JsonObject? e;
            try
            {
                e = JsonNode.Parse(line) as JsonObject;
            }
            catch (JsonException)
            {
                continue;
            }
            if (e is null) continue;
            var type = (string?)e["type"];
            if (type == "done") done = true;
            if (e["step"] is not JsonValue s || !s.TryGetValue(out int step)) continue;
            switch (type)
            {
                case "tool_call":
                    calls[step] = ((string?)e["tool"] ?? "", e["arguments"]?.ToJsonString(json));
                    lastStep = Math.Max(lastStep, step);
                    break;
                case "tool_result" when calls.Remove(step, out var call):
                    steps.Add(new ReviewStep(call.Tool, call.Arguments, e["result"]?.ToJsonString(json) ?? "null",
                        e["evidence"]?.Deserialize<RecordsEvidence>(json)));
                    break;
                case "error" when calls.Remove(step, out var call):
                    steps.Add(new ReviewStep(call.Tool, call.Arguments,
                        JsonSerializer.Serialize(new ToolError($"The review service failed: {(string?)e["error"]}"), json), null));
                    break;
            }
        }
        return new AuditLogHistory(steps, lastStep, done);
    }
}
