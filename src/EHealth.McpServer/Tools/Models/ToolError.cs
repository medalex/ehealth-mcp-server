using System.Text.Json.Serialization;

namespace EHealth.McpServer.Tools.Models;

// A tool call that could not be answered: an unknown tool, an unknown source, no policy, a signal submitted twice or
// incomplete. The agent gets it as a tool result with isError and can go on.
public sealed record ToolError([property: JsonPropertyName("error")] string Error);
