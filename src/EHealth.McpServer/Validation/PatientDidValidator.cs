namespace EHealth.McpServer.Validation;

// Checks the patient of a run when the server starts. The patient is given as a DID, did:mfssia:patient:<uuid>,
// with the uuid in lower case: the one identifier of a patient in the APIs, in MFSSIA and the DKG and in the
// access tokens. A run started with another spelling fails here, at the start, and not later as a refused or
// failed get_records that would look like a mistake of the model.
public static class PatientDidValidator
{
    public const string Prefix = "did:mfssia:patient:";

    public static bool IsValid(string? value) =>
        value is not null
        && value.StartsWith(Prefix, StringComparison.Ordinal)
        && Guid.TryParseExact(value.AsSpan(Prefix.Length), "D", out var id)
        && value.AsSpan(Prefix.Length).SequenceEqual(id.ToString());
}
