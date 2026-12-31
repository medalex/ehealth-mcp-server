using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace EHealth.McpServer.Tools.Models;

// The accepted submission of a review as kept on disk (see SignalStore): its idempotency key, all the arguments of the
// call as the agent gave them, and the result the agent was answered.
public sealed record StoredSignal(
    [property: JsonPropertyName("idempotency_key")] string IdempotencyKey,
    [property: JsonPropertyName("arguments")] JsonObject Arguments,
    [property: JsonPropertyName("result")] JsonObject Result);
