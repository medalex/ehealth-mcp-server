using System.Text.Json;
using EHealth.McpServer.Tools.Models;

namespace EHealth.McpServer.Tools;

// The accepted signal of a review on disk, so that a repeated submit_signal is recognized after the server restarts.
// One file per review holds the idempotency key, the arguments and the result together. It is written to a temporary
// file, flushed to disk and moved over the old one, so that a crash leaves either the whole submission or none.
// Every submission is decided under the exclusive lock of a lock file next to it: two calls, in one server or in two
// servers of the same review, cannot both find the store empty and keep two signals.
public sealed class SignalStore(string path, JsonSerializerOptions json)
{
    public static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(10);

    public StoredSignal? Read() =>
        File.Exists(path) ? JsonSerializer.Deserialize<StoredSignal>(File.ReadAllText(path), json) : null;

    public void Write(StoredSignal signal)
    {
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, signal, json);
            stream.Flush(flushToDisk: true);
        }
        File.Move(temp, path, overwrite: true);
    }

    // Runs action while holding the lock; waits for it at most LockTimeout (then IOException).
    public async Task<T> LockedAsync<T>(Func<T> action, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + LockTimeout;
        while (true)
        {
            FileStream lockFile;
            try
            {
                lockFile = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (DateTime.UtcNow < deadline)
            {
                await Task.Delay(50, ct);
                continue;
            }
            using (lockFile) return action();
        }
    }
}
