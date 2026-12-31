using System.Text.Json;
using System.Text.Json.Nodes;
using EHealth.McpServer.Audit.Events.Models;
using EHealth.McpServer.Tools.Models;
using EHealth.McpServer.Validation;

namespace EHealth.McpServer.Tools;

// submit_signal: takes the review signal, once per review. Every call carries an idempotency key, so that a call
// repeated by the agent runtime (its answer was lost, say) does not count as a second signal. Decided under the lock
// of the store (see SignalStore), against the signal kept there:
//   none kept                               the signal is kept with its key, arguments and result, and accepted
//   same key, all arguments the same        a repetition: the kept result is answered again, nothing is kept
//   same key, any argument differs          a conflict: an error naming the arguments that differ, nothing is kept
//   another key                             the signal was already submitted: an error, nothing is kept
// All the arguments are compared, the key included. A call that lacks a required argument is an error and is not
// compared. Whether the signal conforms to its schema is checked by the evaluation (SHACL), not here.
public sealed class SubmitSignalTool(SignalStore store, JsonSerializerOptions json)
{
    public async Task<SubmitAnswer> RunAsync(JsonObject? arguments, CancellationToken ct = default)
    {
        var missing = SignalValidator.Missing(arguments);
        if (missing.Count > 0) return new SubmitAnswer(new ToolError("Missing: " + string.Join(", ", missing)), null, null);
        var key = SignalValidator.Key(arguments)!;

        return await store.LockedAsync(() =>
        {
            var kept = store.Read();
            if (kept is null)
            {
                var accepted = new SignalAccepted();
                store.Write(new StoredSignal(key, arguments!.DeepClone().AsObject(),
                    JsonSerializer.SerializeToNode(accepted, json)!.AsObject()));
                return new SubmitAnswer(accepted, SignalOf(arguments!), new SignalSubmission(key, SubmissionOutcome.Accepted));
            }
            if (kept.IdempotencyKey != key)
                return new SubmitAnswer(new ToolError("The signal was already submitted"), null,
                    new SignalSubmission(key, SubmissionOutcome.AlreadySubmitted));

            var differing = kept.Arguments.Select(p => p.Key).Union(arguments!.Select(p => p.Key))
                .Where(name => !JsonNode.DeepEquals(kept.Arguments[name], arguments![name])).ToList();
            if (differing.Count > 0)
                return new SubmitAnswer(new ToolError(
                        $"The idempotency key '{key}' was already used with other arguments ({string.Join(", ", differing)}); nothing was submitted"),
                    null, new SignalSubmission(key, SubmissionOutcome.Conflict));
            return new SubmitAnswer(kept.Result.DeepClone(), null, new SignalSubmission(key, SubmissionOutcome.Replayed));
        }, ct);
    }

    // The signal kept for the review, if any.
    public StoredSignal? Kept() => store.Read();

    // The review signal of the arguments of a call: all of them but the idempotency key.
    public static JsonObject SignalOf(JsonObject arguments)
    {
        var signal = arguments.DeepClone().AsObject();
        signal.Remove(SignalValidator.IdempotencyKey);
        return signal;
    }
}
