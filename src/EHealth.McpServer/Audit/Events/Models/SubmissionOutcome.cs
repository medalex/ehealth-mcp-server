using System.Text.Json.Serialization;

namespace EHealth.McpServer.Audit.Events.Models;

// The outcomes of a submit_signal call (see SubmitSignalTool):
//   accepted           a new signal, kept and accepted
//   replayed           the same key and the same arguments as the kept signal: the kept result answered again
//   conflict           the same key as the kept signal with other arguments: refused, nothing kept
//   already_submitted  another key while a signal is kept: refused, nothing kept
[JsonConverter(typeof(JsonStringEnumConverter<SubmissionOutcome>))]
public enum SubmissionOutcome
{
    [JsonStringEnumMemberName("accepted")] Accepted,
    [JsonStringEnumMemberName("replayed")] Replayed,
    [JsonStringEnumMemberName("conflict")] Conflict,
    [JsonStringEnumMemberName("already_submitted")] AlreadySubmitted,
}
