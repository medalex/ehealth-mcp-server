namespace EHealth.McpServer.Mfssia.Models;

// A unit conversion as read from the DKG (an rx:NumericBridge asset): a value of the metric in FromUnit times Factor
// is the value in ToUnit.
public sealed record Bridge(string Metric, string FromUnit, string ToUnit, decimal Factor);
