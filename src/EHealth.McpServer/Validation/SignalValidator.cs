using System.Text.Json.Nodes;

namespace EHealth.McpServer.Validation;

// Checks the arguments of submit_signal: the fields every review signal must have, and the idempotency key of the
// call, a string that is not empty. Only their presence is checked here; whether the signal conforms to its schema is
// checked by the evaluation (SHACL), not by the server.
public static class SignalValidator
{
    public const string IdempotencyKey = "idempotency_key";

    public static readonly string[] Required = ["source_statuses", "fact_statuses", "issues", "outcome", "summary"];

    // The required arguments the call lacks; empty when it has them all.
    public static IReadOnlyList<string> Missing(JsonObject? arguments) =>
        (Key(arguments) is null ? [IdempotencyKey] : Array.Empty<string>())
            .Concat(Required.Where(f => arguments?[f] is null)).ToList();

    // The idempotency key of the call; null when it has none.
    public static string? Key(JsonObject? arguments) =>
        arguments?[IdempotencyKey] is JsonValue value && value.TryGetValue(out string? key) && key.Length > 0 ? key : null;
}
