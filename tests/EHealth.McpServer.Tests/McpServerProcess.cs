using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace EHealth.McpServer.Tests;

// The server as a process of its own, spoken to over stdio as an agent runtime does: one JSON-RPC message per line.
// Several requests can be in flight at once; each answer is matched to its request by id. Every line on stdout that
// is not a JSON-RPC message is kept in NonProtocolLines (stdout must carry the protocol only).
public sealed class McpServerProcess : IAsyncDisposable
{
    public static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(30);

    private readonly Process _process;
    private readonly ConcurrentDictionary<long, TaskCompletionSource<JsonObject>> _pending = new();
    private readonly Task _reader;
    private long _id;

    public List<string> NonProtocolLines { get; } = [];

    private McpServerProcess(Process process)
    {
        _process = process;
        _reader = Task.Run(ReadAsync);
    }

    public static async Task<McpServerProcess> StartAsync(ReviewFiles files, string condition = "C3")
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "EHealth.McpServer.dll"));
        foreach (var arg in files.Arguments(condition)) start.ArgumentList.Add(arg);
        var process = Process.Start(start) ?? throw new InvalidOperationException("The server did not start");
        process.ErrorDataReceived += (_, _) => { };
        process.BeginErrorReadLine();

        var server = new McpServerProcess(process);
        await server.RequestAsync("initialize", new JsonObject
        {
            ["protocolVersion"] = "2025-06-18",
            ["capabilities"] = new JsonObject(),
            ["clientInfo"] = new JsonObject { ["name"] = "tests", ["version"] = "0" },
        });
        await server.NotifyAsync("notifications/initialized");
        return server;
    }

    // Sends a request and returns its id, without waiting for the answer.
    public async Task<long> SendAsync(string method, JsonObject? parameters = null)
    {
        var id = Interlocked.Increment(ref _id);
        _pending[id] = new TaskCompletionSource<JsonObject>(TaskCreationOptions.RunContinuationsAsynchronously);
        await WriteAsync(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = parameters });
        return id;
    }

    public async Task<JsonObject> AnswerAsync(long id) => await _pending[id].Task.WaitAsync(AnswerTimeout);

    public async Task<JsonObject> RequestAsync(string method, JsonObject? parameters = null) =>
        await AnswerAsync(await SendAsync(method, parameters));

    // tools/call: the result of the call (content, structuredContent, isError).
    public async Task<JsonObject> CallAsync(string tool, JsonObject arguments) =>
        Result(await RequestAsync("tools/call", new JsonObject { ["name"] = tool, ["arguments"] = arguments }));

    public Task<long> SendCallAsync(string tool, JsonObject arguments) =>
        SendAsync("tools/call", new JsonObject { ["name"] = tool, ["arguments"] = arguments });

    public static JsonObject Result(JsonObject answer) =>
        answer["result"] as JsonObject ?? throw new InvalidOperationException($"Not a result: {answer.ToJsonString()}");

    // Closes stdin, as the agent runtime does at the end of a review, and waits for the server to stop.
    public async Task StopAsync()
    {
        _process.StandardInput.Close();
        await _process.WaitForExitAsync().WaitAsync(AnswerTimeout);
        await _reader;
    }

    // Kills the server at once, as a crash would.
    public void Kill()
    {
        _process.Kill(entireProcessTree: true);
        _process.WaitForExit();
    }

    public int ExitCode => _process.ExitCode;

    public async ValueTask DisposeAsync()
    {
        if (!_process.HasExited) Kill();
        _process.Dispose();
        await Task.CompletedTask;
    }

    private async Task NotifyAsync(string method) =>
        await WriteAsync(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = method });

    private readonly SemaphoreSlim _write = new(1, 1);

    private async Task WriteAsync(JsonObject message)
    {
        await _write.WaitAsync();
        try
        {
            await _process.StandardInput.WriteLineAsync(message.ToJsonString());
            await _process.StandardInput.FlushAsync();
        }
        finally
        {
            _write.Release();
        }
    }

    private async Task ReadAsync()
    {
        while (await _process.StandardOutput.ReadLineAsync() is { } line)
        {
            JsonObject? message = null;
            try
            {
                message = JsonNode.Parse(line) as JsonObject;
            }
            catch (JsonException)
            {
            }
            if (message?["jsonrpc"]?.GetValue<string>() != "2.0")
            {
                lock (NonProtocolLines) NonProtocolLines.Add(line);
                continue;
            }
            if (message["id"] is JsonValue id && id.TryGetValue(out long n) && _pending.TryGetValue(n, out var answer))
                answer.TrySetResult(message);
        }
        foreach (var answer in _pending.Values) answer.TrySetException(new EndOfStreamException("The server stopped"));
    }
}

// The files of one review in a directory of its own: the audit log and, next to it, the kept signal.
public sealed class ReviewFiles : IDisposable
{
    public string Directory { get; } = System.IO.Directory.CreateTempSubdirectory("ehealth-mcp-tests-").FullName;

    public string AuditLog => Path.Combine(Directory, "audit.ndjson");
    public string SignalStore => AuditLog + ".signal.json";

    // A synthetic review: a patient and a physician of the test data, and a source and MFSSIA on a closed port.
    public IEnumerable<string> Arguments(string condition) =>
    [
        "--Review:PatientDid=did:mfssia:patient:00000000-0000-0000-0000-000000000001",
        "--Review:PhysicianId=00000000-0000-0000-0002-000000000001",
        $"--Review:Condition={condition}",
        "--Review:RunId=tests",
        $"--Review:AuditLog={AuditLog}",
        "--MfssiaUrl=http://127.0.0.1:9/api",
        "--Sources:lab-a=http://127.0.0.1:9",
    ];

    // The events of the audit log; a line that is not JSON (written by a server killed while writing) is left out.
    public List<JsonObject> Events() => File.Exists(AuditLog)
        ? File.ReadAllLines(AuditLog).Select(Parse).OfType<JsonObject>().ToList()
        : [];

    private static JsonObject? Parse(string line)
    {
        try
        {
            return JsonNode.Parse(line) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public List<JsonObject> Events(string type) => Events().Where(e => (string?)e["type"] == type).ToList();

    public JsonObject? Kept() => File.Exists(SignalStore) ? JsonNode.Parse(File.ReadAllText(SignalStore))!.AsObject() : null;

    public void Dispose()
    {
        try
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
