namespace EHealth.McpServer.Mfssia.Models;

// A prescription policy as read from the DKG (an rx:ClinicalPolicy asset): the metric, how it is compared with the
// threshold, the unit of the threshold, and how old the value may be, in seconds.
public sealed record Policy(string Metric, string Operator, decimal Threshold, string? Unit, long DeltaMaxSeconds);
