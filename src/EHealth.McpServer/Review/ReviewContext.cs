namespace EHealth.McpServer.Review;

// What one review is about: the patient (by DID), the physician on whose behalf access is requested, the run
// (MFSSIA records its decisions under it in the audit log) and the condition of the evaluation.
public sealed record ReviewContext(string PatientDid, string PhysicianId, string? RunId, EvaluationCondition EvaluationCondition)
{
    // get_records tells the agent the state of the source and its reason (C1, C3).
    public bool ReportsSourceStatus => EvaluationCondition is EvaluationCondition.C1 or EvaluationCondition.C3;

    // submit_signal asks for the records the signal relies on (relied_on) and the evidence that could not be
    // obtained (missed) (C2, C3).
    public bool RequiresEvidenceDeclaration => EvaluationCondition is EvaluationCondition.C2 or EvaluationCondition.C3;
}
