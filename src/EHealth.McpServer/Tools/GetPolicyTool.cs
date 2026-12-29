using System.Globalization;
using System.Text.Json.Nodes;
using EHealth.McpServer.Mfssia;
using EHealth.McpServer.Mfssia.Models;
using EHealth.McpServer.Tools.Models;

namespace EHealth.McpServer.Tools;

// get_policy: the prescription policy for one medication, read from the DKG through the governance
// API of the ZKP framework (served by the MFSSIA service). As in the ZKP prototype, the policy is an
// rx:ClinicalPolicy asset (GET rx-governance/policies), unit conversions are rx:NumericBridge assets
// (GET rx-governance/bridges), and the classes of a medication come from the governance
// contraindication closure (GET contraindication/proof). Only the wording of the rules and the
// allergy rule, which is the same for every policy, are written here.
// The answer for metformin is frozen in ai-agent-evaluation/expected/get_policy-metformin.json for the oracle.
public sealed class GetPolicyTool(MfssiaClient mfssia)
{
    // Index spaces of the contraindication closure, as in
    // mfssia-ehealth/src/modules/contraindication/contraindication.service.ts
    // (DRUG_IDS = [105, 103, 107]; substance ids 0=Metformin, 1=Penicillin, 2=Amoxicillin).
    private static readonly Dictionary<string, int> DrugIds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["metformin"] = 105, ["penicillin"] = 103, ["amoxicillin"] = 107,
    };
    private static readonly string[] Substances = ["Metformin", "Penicillin", "Amoxicillin"];

    private static readonly Dictionary<string, string> OperatorText = new()
    {
        [">="] = "at least", ["<="] = "at most", ["="] = "equal to", ["!="] = "not equal to",
    };

    private const long SecondsPerDay = 86400;


    // The policy (PolicyResult), or a ToolError when there is none for the medication.
    public async Task<object> RunAsync(string medication, CancellationToken ct = default)
    {
        var code = medication.Trim().ToLowerInvariant();
        if (!DrugIds.TryGetValue(code, out var drugId))
            return new ToolError($"No policy for medication '{medication}'");

        var medicationUrn = $"urn:rx:medication:{code}";
        var policies = MfssiaClient.Rows(await mfssia.GetAsync("rx-governance/policies", ct))
            .Where(r => MfssiaClient.Term(r, "appliesToMedication") == medicationUrn)
            .Select(r => new Policy(
                MfssiaClient.Term(r, "clinicalCondition")!,
                MfssiaClient.Term(r, "comparisonOperator")!,
                decimal.Parse(MfssiaClient.Term(r, "threshold")!, CultureInfo.InvariantCulture),
                MfssiaClient.Term(r, "thresholdUnit") is { Length: > 0 } u ? u : null,
                (long)decimal.Parse(MfssiaClient.Term(r, "deltaMax")!, CultureInfo.InvariantCulture)))
            .ToList();
        if (policies.Count == 0)
            return new ToolError($"No policy for medication '{medication}' in the DKG");

        var bridges = (await mfssia.GetAsync("rx-governance/bridges", ct) as JsonArray ?? [])
            .OfType<JsonObject>()
            .Select(b => new Bridge(
                b["metric"]!.GetValue<string>(), b["fromUnit"]!.GetValue<string>(),
                b["toUnit"]!.GetValue<string>(), b["factor"]!.GetValue<decimal>()))
            .ToList();

        var classes = new List<string>();
        for (var substance = 0; substance < Substances.Length; substance++)
        {
            var proof = await mfssia.GetAsync($"contraindication/proof?substance={substance}&drug={drugId}", ct);
            if (proof?["value"]?.GetValue<int>() == 1) classes.Add(Substances[substance]);
        }

        return Assemble(medication, policies, bridges, classes);
    }

    public static PolicyResult Assemble(string medication, IReadOnlyList<Policy> policies,
        IReadOnlyList<Bridge> bridges, IReadOnlyList<string> classes)
    {
        var facts = new List<PolicyFact>();
        var conversions = new List<UnitConversion>();
        foreach (var p in policies)
        {
            var maxAgeDays = p.DeltaMaxSeconds / SecondsPerDay;
            var threshold = Number(p.Threshold);
            var unitText = p.Unit is null ? "" : $" {p.Unit}";
            facts.Add(new PolicyFact(p.Metric,
                $"The most recent {p.Metric} is {OperatorText.GetValueOrDefault(p.Operator, p.Operator)} " +
                $"{threshold.ToString(CultureInfo.InvariantCulture)}{unitText} and is not older than {maxAgeDays} days.",
                new ThresholdRule(p.Metric, p.Operator, threshold, p.Unit, maxAgeDays)));
            conversions.AddRange(bridges.Where(b => b.Metric == p.Metric && b.ToUnit == p.Unit)
                .Select(b => new UnitConversion(b.Metric, b.FromUnit, b.ToUnit, Number(b.Factor))));
        }

        facts.Add(new PolicyFact("allergy",
            "The patient has no recorded allergy to the medication or to a class it belongs to.",
            new AllergyRule(classes.ToList())));

        return new PolicyResult(medication, facts, classes.ToList(), conversions);
    }

    // A number as written in the policy, without trailing zeros (30, not 30.0).
    private static decimal Number(decimal d) => d / 1.0000000000000000000000000000m;
}
