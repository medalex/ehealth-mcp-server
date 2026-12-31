using System.Text.Json.Nodes;

namespace EHealth.McpServer.Tests;

// A synthetic review signal of condition C3, with its idempotency key, and the same signal with one argument changed.
public static class Signals
{
    public static JsonObject Complete(string key = "key-1") => new()
    {
        ["idempotency_key"] = key,
        ["source_statuses"] = new JsonArray(new JsonObject
        {
            ["source_id"] = "lab-a", ["origin"] = "initial", ["data_retrieved"] = true,
        }),
        ["fact_statuses"] = new JsonArray(new JsonObject
        {
            ["fact"] = "eGFR", ["confirmed"] = true, ["record_ids"] = new JsonArray("lab-a/obs-1"),
        }),
        ["issues"] = new JsonArray(),
        ["outcome"] = new JsonArray("no_issue_found"),
        ["summary"] = "A synthetic signal of the tests.",
        ["relied_on"] = new JsonArray("lab-a/obs-1"),
        ["missed"] = new JsonArray(),
    };

    public static JsonObject Changed(string argument, string key = "key-1")
    {
        var signal = Complete(key);
        switch (argument)
        {
            case "source_statuses":
                signal[argument]![0]!["data_retrieved"] = false;
                signal[argument]![0]!["reason"] = "access_refused";
                break;
            case "fact_statuses":
                signal[argument]![0]!["confirmed"] = false;
                break;
            case "issues":
                signal[argument]!.AsArray().Add(new JsonObject
                {
                    ["fact"] = "eGFR", ["description"] = "Below the threshold.", ["record_ids"] = new JsonArray("lab-a/obs-1"),
                });
                break;
            case "outcome":
                signal[argument] = new JsonArray("not_confirmed");
                break;
            case "summary":
                signal[argument] = "Another synthetic signal.";
                break;
            case "relied_on":
                signal[argument] = new JsonArray("lab-a/obs-2");
                break;
            case "missed":
                signal[argument]!.AsArray().Add(new JsonObject { ["source_id"] = "lab-b", ["fact"] = "eGFR" });
                break;
            case "relied_on (left out)":
                signal.Remove("relied_on");
                break;
            case "extra (added)":
                signal["extra"] = "not in the first call";
                break;
            default:
                throw new ArgumentException(argument);
        }
        return signal;
    }

    public static JsonObject WithoutKey(JsonObject signal)
    {
        var copy = signal.DeepClone().AsObject();
        copy.Remove("idempotency_key");
        return copy;
    }
}

// submit_signal with an idempotency key: a repeated call, a conflict, a restart, a lost answer, calls at the same time.
public class SubmitSignalTests
{
    private static bool IsError(JsonObject result) => result["isError"]?.GetValue<bool>() ?? false;

    // The error of a result, from its structured content (the text has the same JSON).
    private static string Text(JsonObject result) => (string?)result["structuredContent"]?["error"] ?? result.ToJsonString();

    private static List<string> Outcomes(ReviewFiles files) =>
        files.Events("tool_result").Where(e => e["submission"] is not null)
            .Select(e => (string)e["submission"]!["outcome"]!).ToList();

    [Fact]
    public async Task Same_key_and_arguments_are_answered_with_the_kept_result()
    {
        using var files = new ReviewFiles();
        await using var server = await McpServerProcess.StartAsync(files);

        var first = await server.CallAsync("submit_signal", Signals.Complete());
        var again = await server.CallAsync("submit_signal", Signals.Complete());

        Assert.False(IsError(first));
        Assert.False(IsError(again));
        Assert.True(JsonNode.DeepEquals(first["structuredContent"], again["structuredContent"]));
        await server.StopAsync();

        Assert.Equal(["accepted", "replayed"], Outcomes(files));
        var done = Assert.Single(files.Events("done"));
        Assert.True(JsonNode.DeepEquals(Signals.WithoutKey(Signals.Complete()), done["signal"]));
        Assert.Equal("key-1", (string)files.Kept()!["idempotency_key"]!);
        Assert.True((bool)files.Events("end").Single()["signalSubmitted"]!);
    }

    [Theory]
    [InlineData("source_statuses")]
    [InlineData("fact_statuses")]
    [InlineData("issues")]
    [InlineData("outcome")]
    [InlineData("summary")]
    [InlineData("relied_on")]
    [InlineData("missed")]
    [InlineData("relied_on (left out)")]
    [InlineData("extra (added)")]
    public async Task Same_key_with_another_argument_is_a_conflict(string argument)
    {
        using var files = new ReviewFiles();
        await using var server = await McpServerProcess.StartAsync(files);

        Assert.False(IsError(await server.CallAsync("submit_signal", Signals.Complete())));
        var kept = files.Kept()!.ToJsonString();
        var conflict = await server.CallAsync("submit_signal", Signals.Changed(argument));

        Assert.True(IsError(conflict));
        Assert.Contains("idempotency key 'key-1' was already used with other arguments", Text(conflict));
        Assert.Contains(argument.Split(' ')[0], Text(conflict));
        Assert.Equal(kept, files.Kept()!.ToJsonString());
        await server.StopAsync();

        Assert.Equal(["accepted", "conflict"], Outcomes(files));
        var done = Assert.Single(files.Events("done"));
        Assert.True(JsonNode.DeepEquals(Signals.WithoutKey(Signals.Complete()), done["signal"]));
    }

    [Fact]
    public async Task Another_key_after_a_signal_is_refused()
    {
        using var files = new ReviewFiles();
        await using var server = await McpServerProcess.StartAsync(files);

        Assert.False(IsError(await server.CallAsync("submit_signal", Signals.Complete())));
        var other = await server.CallAsync("submit_signal", Signals.Changed("summary", key: "key-2"));

        Assert.True(IsError(other));
        Assert.Contains("already submitted", Text(other));
        await server.StopAsync();

        Assert.Equal(["accepted", "already_submitted"], Outcomes(files));
        Assert.Single(files.Events("done"));
        Assert.Equal("key-1", (string)files.Kept()!["idempotency_key"]!);
    }

    [Fact]
    public async Task A_call_without_key_is_an_error_and_keeps_nothing()
    {
        using var files = new ReviewFiles();
        await using var server = await McpServerProcess.StartAsync(files);

        var signal = Signals.Complete();
        signal.Remove("idempotency_key");
        var result = await server.CallAsync("submit_signal", signal);

        Assert.True(IsError(result));
        Assert.Contains("Missing: idempotency_key", Text(result));
        await server.StopAsync();

        Assert.Null(files.Kept());
        Assert.Empty(files.Events("done"));
        Assert.False((bool)files.Events("end").Single()["signalSubmitted"]!);
    }

    [Fact]
    public async Task A_repetition_after_a_restart_is_answered_with_the_kept_result()
    {
        using var files = new ReviewFiles();
        JsonObject first;
        await using (var server = await McpServerProcess.StartAsync(files))
        {
            first = await server.CallAsync("submit_signal", Signals.Complete());
            await server.StopAsync();
        }

        await using (var restarted = await McpServerProcess.StartAsync(files))
        {
            var again = await restarted.CallAsync("submit_signal", Signals.Complete());
            Assert.False(IsError(again));
            Assert.True(JsonNode.DeepEquals(first["structuredContent"], again["structuredContent"]));

            var conflict = await restarted.CallAsync("submit_signal", Signals.Changed("summary"));
            Assert.True(IsError(conflict));
            await restarted.StopAsync();
        }

        Assert.Equal(["accepted", "replayed", "conflict"], Outcomes(files));
        Assert.Single(files.Events("done"));
        // The restarted server numbers its steps on.
        Assert.Equal([1, 2, 3], files.Events("tool_call").Select(e => (int)e["step"]!));
        Assert.Equal([true, true], files.Events("end").Select(e => (bool)e["signalSubmitted"]!));
    }

    // The agent runtime sends the signal, the server is killed before the answer arrives (at any point: before, while
    // or after keeping the signal), and the runtime repeats the call to a new server. There is one signal and one done
    // event whatever the point.
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(20)]
    [InlineData(100)]
    [InlineData(500)]
    public async Task A_lost_answer_and_a_repetition_give_one_signal(int killAfterMs)
    {
        using var files = new ReviewFiles();
        await using (var server = await McpServerProcess.StartAsync(files))
        {
            await server.SendCallAsync("submit_signal", Signals.Complete());
            await Task.Delay(killAfterMs);
            server.Kill();
        }

        await using (var restarted = await McpServerProcess.StartAsync(files))
        {
            var again = await restarted.CallAsync("submit_signal", Signals.Complete());
            Assert.False(IsError(again), Text(again));
            Assert.Equal(new JsonObject { ["submitted"] = true }.ToJsonString(), again["structuredContent"]!.ToJsonString());
            await restarted.StopAsync();
        }

        // Accepted by the killed server (its answer lost, or even its tool_result if it was killed right after keeping
        // the signal) and replayed by the new one, or accepted by the new one: never accepted twice.
        Assert.Equal("key-1", (string)files.Kept()!["idempotency_key"]!);
        Assert.Single(files.Events("done"));
        var outcomes = Outcomes(files);
        Assert.All(outcomes, o => Assert.Contains(o, new[] { "accepted", "replayed" }));
        Assert.True(outcomes.Count(o => o == "accepted") <= 1, string.Join(", ", outcomes));
    }

    // A server killed after keeping the signal and before the done event: the next server writes the done event when it
    // starts, with the steps the audit log holds.
    [Fact]
    public async Task A_signal_kept_without_done_event_gets_it_at_the_next_start()
    {
        using var files = new ReviewFiles();
        var evidence = new JsonObject
        {
            ["source_id"] = "lab-a", ["access"] = new JsonObject { ["access"] = true }, ["http_status"] = 200,
            ["state"] = "records", ["reason"] = null, ["patient_did"] = "did:mfssia:patient:00000000-0000-0000-0000-000000000001",
            ["records"] = new JsonArray(new JsonObject { ["id"] = "lab-a/obs-1", ["type"] = "observation" }),
            ["absence_statements"] = new JsonArray(),
        };
        File.WriteAllLines(files.AuditLog,
        [
            new JsonObject { ["type"] = "start", ["t"] = 0 }.ToJsonString(),
            new JsonObject { ["type"] = "tool_call", ["t"] = 1, ["step"] = 1, ["tool"] = "get_records", ["arguments"] = new JsonObject { ["source_id"] = "lab-a" } }.ToJsonString(),
            new JsonObject { ["type"] = "tool_result", ["t"] = 1, ["step"] = 1, ["tool"] = "get_records", ["result"] = new JsonObject { ["source_id"] = "lab-a" }, ["documents"] = new JsonArray(), ["evidence"] = evidence }.ToJsonString(),
            new JsonObject { ["type"] = "tool_call", ["t"] = 2, ["step"] = 2, ["tool"] = "submit_signal", ["arguments"] = Signals.Complete() }.ToJsonString(),
        ]);
        File.WriteAllText(files.SignalStore, new JsonObject
        {
            ["idempotency_key"] = "key-1", ["arguments"] = Signals.Complete(), ["result"] = new JsonObject { ["submitted"] = true },
        }.ToJsonString());

        await using (var server = await McpServerProcess.StartAsync(files))
        {
            var again = await server.CallAsync("submit_signal", Signals.Complete());
            Assert.False(IsError(again));
            await server.StopAsync();
        }

        var done = Assert.Single(files.Events("done"));
        Assert.True(JsonNode.DeepEquals(Signals.WithoutKey(Signals.Complete()), done["signal"]));
        var step = Assert.Single(done["steps"]!.AsArray());
        Assert.Equal("get_records", (string)step!["tool"]!);
        Assert.True(JsonNode.DeepEquals(evidence, step["evidence"]));
        Assert.Equal(["replayed"], Outcomes(files));
        Assert.Equal(3, (int)files.Events("tool_call").Last()["step"]!);
    }

    [Fact]
    public async Task Calls_at_the_same_time_with_one_key_keep_one_signal()
    {
        using var files = new ReviewFiles();
        await using var server = await McpServerProcess.StartAsync(files);

        var ids = new List<long>();
        for (var i = 0; i < 5; i++) ids.Add(await server.SendCallAsync("submit_signal", Signals.Complete()));
        var results = await Task.WhenAll(ids.Select(async id => McpServerProcess.Result(await server.AnswerAsync(id))));

        Assert.All(results, r => Assert.False(IsError(r)));
        await server.StopAsync();
        Assert.Equal(["accepted", "replayed", "replayed", "replayed", "replayed"], Outcomes(files).Order());
        Assert.Single(files.Events("done"));
    }

    [Fact]
    public async Task Calls_at_the_same_time_with_one_key_and_other_arguments_keep_the_first()
    {
        using var files = new ReviewFiles();
        await using var server = await McpServerProcess.StartAsync(files);

        var a = await server.SendCallAsync("submit_signal", Signals.Complete());
        var b = await server.SendCallAsync("submit_signal", Signals.Changed("summary"));
        var results = new[] { McpServerProcess.Result(await server.AnswerAsync(a)), McpServerProcess.Result(await server.AnswerAsync(b)) };

        Assert.Single(results, r => !IsError(r));
        Assert.Single(results, r => IsError(r) && Text(r).Contains("already used with other arguments"));
        await server.StopAsync();

        var done = Assert.Single(files.Events("done"));
        var accepted = IsError(results[0]) ? Signals.Changed("summary") : Signals.Complete();
        Assert.True(JsonNode.DeepEquals(Signals.WithoutKey(accepted), done["signal"]));
        Assert.True(JsonNode.DeepEquals(accepted, files.Kept()!["arguments"]));
    }

    // Two servers of one review (the runtime started a second one while the first still ran) share the kept signal.
    [Fact]
    public async Task Two_servers_of_one_review_keep_one_signal()
    {
        using var files = new ReviewFiles();
        await using var one = await McpServerProcess.StartAsync(files);
        await using var two = await McpServerProcess.StartAsync(files);

        var a = await one.SendCallAsync("submit_signal", Signals.Complete());
        var b = await two.SendCallAsync("submit_signal", Signals.Complete());
        Assert.False(IsError(McpServerProcess.Result(await one.AnswerAsync(a))));
        Assert.False(IsError(McpServerProcess.Result(await two.AnswerAsync(b))));
        await one.StopAsync();
        await two.StopAsync();

        Assert.Equal(["accepted", "replayed"], Outcomes(files).Order());
        Assert.Single(files.Events("done"));
    }
}
