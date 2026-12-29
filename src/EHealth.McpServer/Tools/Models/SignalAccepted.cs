using System.Text.Json.Serialization;

namespace EHealth.McpServer.Tools.Models;

// The answer of submit_signal when the signal is accepted.
public sealed record SignalAccepted
{
    [JsonPropertyName("submitted")]
    public bool Submitted => true;
}
