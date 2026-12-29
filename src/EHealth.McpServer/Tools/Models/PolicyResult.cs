using System.Text.Json.Serialization;

namespace EHealth.McpServer.Tools.Models;

// The answer of get_policy: the prescription policy for one medication (see GetPolicyTool). The answer for metformin
// is frozen in ai-agent-evaluation/expected/get_policy-metformin.json for the oracle.
public sealed record PolicyResult(
    [property: JsonPropertyName("medication")] string Medication,
    [property: JsonPropertyName("facts")] IReadOnlyList<PolicyFact> Facts,
    [property: JsonPropertyName("medication_classes")] IReadOnlyList<string> MedicationClasses,
    [property: JsonPropertyName("unit_conversions")] IReadOnlyList<UnitConversion> UnitConversions);

// A fact that must be confirmed before the medication is issued, with its rule as text and as a structured rule.
public sealed record PolicyFact(
    [property: JsonPropertyName("fact")] string Fact,
    [property: JsonPropertyName("rule_text")] string RuleText,
    [property: JsonPropertyName("rule")] PolicyRule Rule);

// The structured rule of a fact: a threshold on a lab value, or the allergy rule.
[JsonDerivedType(typeof(ThresholdRule))]
[JsonDerivedType(typeof(AllergyRule))]
public abstract record PolicyRule;

// The most recent value of a metric compared with a threshold, and how old it may be.
public sealed record ThresholdRule(
    [property: JsonPropertyName("metric")] string Metric,
    [property: JsonPropertyName("operator")] string Operator,
    [property: JsonPropertyName("threshold")] decimal Threshold,
    [property: JsonPropertyName("unit")] string? Unit,
    [property: JsonPropertyName("max_age_days")] long MaxAgeDays) : PolicyRule;

// No recorded allergy to the medication or to a class it belongs to.
public sealed record AllergyRule(
    [property: JsonPropertyName("no_allergy_to")] IReadOnlyList<string> NoAllergyTo) : PolicyRule;

// A unit the policy accepts for a metric, and the factor to the unit of the threshold.
public sealed record UnitConversion(
    [property: JsonPropertyName("metric")] string Metric,
    [property: JsonPropertyName("from_unit")] string FromUnit,
    [property: JsonPropertyName("to_unit")] string ToUnit,
    [property: JsonPropertyName("factor")] decimal Factor);
