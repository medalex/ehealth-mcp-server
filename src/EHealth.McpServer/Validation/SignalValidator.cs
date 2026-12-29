using System.Text.Json.Nodes;

namespace EHealth.McpServer.Validation;

// Checks the arguments of submit_signal: the fields every review signal must have. Only their presence is checked
// here; whether the signal conforms to its schema is checked by the evaluation (SHACL), not by the server.
public static class SignalValidator
{
    public static readonly string[] Required = ["source_statuses", "fact_statuses", "issues", "outcome", "summary"];

    // The required fields the signal lacks; empty when it has them all.
    public static IReadOnlyList<string> Missing(JsonObject? signal) =>
        Required.Where(f => signal?[f] is null).ToList();
}
