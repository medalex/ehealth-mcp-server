using EHealth.McpServer.Review;

namespace EHealth.McpServer.Validation;

// Checks the configuration of a run when the server starts (see Program.cs for the settings). Every problem found
// is returned, so that a wrong launch is reported at once and in full; with any problem the server does not start.
public static class StartupConfigValidator
{
    public static IReadOnlyList<string> Validate(string? patientDid, string? physicianId, string? condition,
        IReadOnlyDictionary<string, string> sourceUrls, string? mfssiaUrl, string? signalStore)
    {
        var problems = new List<string>();
        if (!PatientDidValidator.IsValid(patientDid))
            problems.Add($"Review:PatientDid must be a DID {PatientDidValidator.Prefix}<uuid>");
        if (string.IsNullOrWhiteSpace(physicianId))
            problems.Add("Review:PhysicianId is required");
        if (!string.IsNullOrEmpty(condition) && !Enum.TryParse<EvaluationCondition>(condition, true, out _))
            problems.Add($"Review:Condition must be one of {string.Join(", ", Enum.GetNames<EvaluationCondition>())}");
        if (sourceUrls.Count == 0)
            problems.Add("At least one source is required (Sources:<id>=<url>)");
        foreach (var (id, url) in sourceUrls)
            if (!IsHttpUrl(url)) problems.Add($"Sources:{id} must be an http or https URL");
        if (mfssiaUrl is not null && !IsHttpUrl(mfssiaUrl))
            problems.Add("MfssiaUrl must be an http or https URL");
        if (string.IsNullOrWhiteSpace(signalStore))
            problems.Add("Review:SignalStore is required when Review:AuditLog is not set");
        return problems;
    }

    private static bool IsHttpUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
