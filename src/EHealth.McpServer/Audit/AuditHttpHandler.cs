using System.Diagnostics;
using EHealth.McpServer.Audit.Events;

namespace EHealth.McpServer.Audit;

// Reports every request of the server to MFSSIA and to the sources into the audit log.
public sealed class AuditHttpHandler(AuditLogWriter auditLog) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var method = request.Method.Method;
        var url = request.RequestUri?.ToString() ?? "";
        var clock = Stopwatch.StartNew();
        try
        {
            var response = await base.SendAsync(request, ct);
            await auditLog.WriteAsync(new HttpEvent(method, url, (int)response.StatusCode, null, clock.ElapsedMilliseconds), ct);
            return response;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            await auditLog.WriteAsync(new HttpEvent(method, url, null, e.Message, clock.ElapsedMilliseconds), CancellationToken.None);
            throw;
        }
    }
}
