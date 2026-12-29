namespace EHealth.McpServer.Review;

// The conditions of the evaluation, by their codes in the test plan and the paper: given by the runner
// (Review:Condition) and written to the audit log. The code turns them into the two switches of ReviewContext,
// ReportsSourceStatus (C1, C3) and RequiresEvidenceDeclaration (C2, C3). The tools are the same in all four; two
// things differ:
// - what get_records tells the agent: in B and C2 every response without records is an empty list; in C1 and C3
//   the state of the source and the reason are given;
// - what submit_signal asks for: only in C2 and C3 the signal also declares the records it relies on (relied_on)
//   and the evidence that could not be obtained (missed).
public enum EvaluationCondition { B, C1, C2, C3 }
