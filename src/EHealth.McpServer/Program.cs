using System.Text.Json;
using System.Text.Json.Serialization;
using EHealth.McpServer.Audit;
using EHealth.McpServer.Audit.Events;
using EHealth.McpServer.Mfssia;
using EHealth.McpServer.Review;
using EHealth.McpServer.Tools;
using EHealth.McpServer.Validation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

// The MCP server of a prescription review (see ReviewTools), over stdio: the agent starts it for one review.
// Configuration, from the command line (--Review:PatientDid=...) or the environment (Review__PatientDid=...):
//   Review:PatientDid   the patient, did:mfssia:patient:<uuid> (required)
//   Review:PhysicianId  the physician on whose behalf access is requested (required)
//   Review:Condition    B, C1, C2 or C3 (default C3: the agent is told the state of each source and its reason)
//   Review:RunId        the run under which MFSSIA records its access decisions (optional)
//   Review:AuditLog     the file the audit log is appended to (optional; without it, only the service log)
//   Review:SignalStore  the file the accepted signal is kept in (default: the audit log's path + .signal.json;
//                       one of the two is required)
//   MfssiaUrl           the MFSSIA API (default http://localhost:4000/api)
//   Sources:<id>        the base URL of each source the review covers, by source id (the custodian id)
// stdout carries the protocol, so every log goes to stderr.
// The same numbers and times in the log whatever the machine's locale.
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

var config = builder.Configuration;
var patientDid = config["Review:PatientDid"];
var physicianId = config["Review:PhysicianId"];
var sourceUrls = config.GetSection("Sources").GetChildren()
    .Where(s => !string.IsNullOrWhiteSpace(s.Value))
    .ToDictionary(s => s.Key, s => s.Value!);
var conditionText = config["Review:Condition"];
var mfssiaUrl = config["MfssiaUrl"];
var auditPath = config["Review:AuditLog"];
var signalStorePath = config["Review:SignalStore"] ?? (auditPath is null ? null : auditPath + ".signal.json");
var problems = StartupConfigValidator.Validate(patientDid, physicianId, conditionText, sourceUrls, mfssiaUrl, signalStorePath);
if (problems.Count > 0)
{
    foreach (var p in problems) Console.Error.WriteLine(p);
    return 1;
}

var condition = string.IsNullOrEmpty(conditionText) ? EvaluationCondition.C3 : Enum.Parse<EvaluationCondition>(conditionText, true);
var review = new ReviewContext(patientDid!, physicianId!, config["Review:RunId"], condition);

// How the objects of the server are written as JSON: the tool results to the agent, the events of the audit log,
// the requests to MFSSIA. Names are camelCase unless a class names its fields itself (the tool results, in
// snake_case, as the agent sees them); enums by name.
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    Converters = { new JsonStringEnumConverter() },
};

builder.Services.AddSingleton(sp => new AuditLogWriter(auditPath, json, sp.GetRequiredService<ILogger<AuditLogWriter>>()));
builder.Services.AddTransient<AuditHttpHandler>();
builder.Services.AddHttpClient("mfssia", c =>
{
    c.BaseAddress = new Uri((mfssiaUrl ?? MfssiaClient.DefaultBaseUrl).TrimEnd('/') + "/");
    c.Timeout = TimeSpan.FromSeconds(120);
}).AddHttpMessageHandler<AuditHttpHandler>();
builder.Services.AddHttpClient("sources").AddHttpMessageHandler<AuditHttpHandler>();
builder.Services.AddSingleton(sp =>
{
    var http = sp.GetRequiredService<IHttpClientFactory>();
    var mfssia = new MfssiaClient(http.CreateClient("mfssia"), json);
    return new ReviewTools(review, new GetPolicyTool(mfssia),
        new GetRecordsTool(mfssia, http.CreateClient("sources"), sourceUrls, review),
        new SubmitSignalTool(new SignalStore(signalStorePath!, json), json), sp.GetRequiredService<AuditLogWriter>(), json);
});

builder.Services.AddMcpServer(o =>
    {
        o.ServerInfo = new Implementation { Name = "ehealth-review", Version = "0.1.0" };
        o.ServerInstructions = ReviewTools.InstructionsFor(sourceUrls.Keys);
    })
    .WithStdioServerTransport()
    .WithListToolsHandler((ctx, ct) => ValueTask.FromResult(ctx.Services!.GetRequiredService<ReviewTools>().List()))
    .WithCallToolHandler((ctx, ct) => new ValueTask<CallToolResult>(ctx.Services!.GetRequiredService<ReviewTools>().CallAsync(ctx.Params!, ctx.JsonRpcRequest.Id.ToString(), ct)));

var app = builder.Build();
// Taken before the run: the services are disposed when it ends.
var auditLog = app.Services.GetRequiredService<AuditLogWriter>();
var tools = app.Services.GetRequiredService<ReviewTools>();
await auditLog.WriteAsync(StartEvent.For(review, sourceUrls.Keys));
await tools.RecoverAsync(AuditLogHistory.Read(auditPath, json));
await app.RunAsync();
await auditLog.WriteAsync(new EndEvent(tools.SignalSubmitted, tools.Steps));
return 0;
