namespace EHealth.McpServer.Mfssia.Models;

// The request for an access decision to MFSSIA (POST physician-access/check): may the physician read the patient's
// records at the source (custodian)? RunId: MFSSIA records its decision under it in its audit log.
public sealed record AccessCheckRequest(string DoctorId, string PatientId, string CustodianId, string? RunId);
