using System.Text.Json.Serialization;
using EHealth.McpServer.Review;

namespace EHealth.McpServer.Audit.Events;

// start: the server has started for one review, before the agent calls any tool. What the review is about: the
// patient, the physician on whose behalf access is requested, the run (MFSSIA records its access decisions under it),
// the condition of the evaluation and the sources the review covers.
public sealed record StartEvent(string PatientDid, string PhysicianId, string? RunId,
    [property: JsonPropertyName("condition")] EvaluationCondition EvaluationCondition,
    IReadOnlyList<string> Sources) : AuditEvent(AuditEventType.Start)
{
    public static StartEvent For(ReviewContext review, IEnumerable<string> sources) =>
        new(review.PatientDid, review.PhysicianId, review.RunId, review.EvaluationCondition, sources.ToList());

    protected override string Describe() => $"start: condition {EvaluationCondition}, sources {string.Join(", ", Sources)}";
}
