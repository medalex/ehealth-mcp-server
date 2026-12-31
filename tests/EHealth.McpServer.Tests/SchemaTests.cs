using System.Text.Json.Nodes;

namespace EHealth.McpServer.Tests;

// The input schemas as the server gives them in tools/list, and the form of every tool answer.
public class SchemaTests
{
    private static readonly string[] Forbidden = ["$ref", "anyOf", "oneOf"];

    [Theory]
    [InlineData("B")]
    [InlineData("C1")]
    [InlineData("C2")]
    [InlineData("C3")]
    public async Task Schemas_of_tools_list_are_plain(string condition)
    {
        using var files = new ReviewFiles();
        await using var server = await McpServerProcess.StartAsync(files, condition);
        var tools = McpServerProcess.Result(await server.RequestAsync("tools/list"))["tools"]!.AsArray();

        Assert.Equal(["get_policy", "get_records", "submit_signal"], tools.Select(t => (string)t!["name"]!));
        foreach (var tool in tools)
        {
            var schema = tool!["inputSchema"]!.AsObject();
            var problems = new List<string>();
            Check(schema, (string)tool["name"]!, problems);
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }

        var signal = tools.Single(t => (string)t!["name"]! == "submit_signal")!["inputSchema"]!;
        Assert.Contains("idempotency_key", signal["required"]!.AsArray().Select(r => (string)r!));
        Assert.Equal(condition is "C2" or "C3", signal["properties"]!.AsObject().ContainsKey("relied_on"));
        Assert.Equal(condition is "C2" or "C3", signal["properties"]!.AsObject().ContainsKey("missed"));
        await server.StopAsync();
    }

    // No $ref, anyOf or oneOf anywhere; a type is one type, never a list (such as a value or null); every object
    // names all its properties, allows no others, and requires only properties it names.
    private static void Check(JsonNode? node, string path, List<string> problems)
    {
        switch (node)
        {
            case JsonObject o:
                foreach (var key in Forbidden.Where(o.ContainsKey)) problems.Add($"{path}: {key}");
                if (o["type"] is JsonArray) problems.Add($"{path}: type is a list");
                if ((string?)o["type"] == "object")
                {
                    if (o["properties"] is not JsonObject properties) problems.Add($"{path}: object without properties");
                    else if (o["additionalProperties"] is not JsonValue a || a.GetValue<bool>())
                        problems.Add($"{path}: additionalProperties is not false");
                    else
                        foreach (var name in (o["required"] as JsonArray ?? []).Select(r => (string)r!)
                                     .Where(n => !properties.ContainsKey(n)))
                            problems.Add($"{path}: required {name} is not a property");
                }
                foreach (var (key, value) in o) Check(value, $"{path}.{key}", problems);
                break;
            case JsonArray a:
                for (var i = 0; i < a.Count; i++) Check(a[i], $"{path}[{i}]", problems);
                break;
        }
    }

    [Fact]
    public async Task Every_tool_answers_a_json_object()
    {
        using var files = new ReviewFiles();
        await using var server = await McpServerProcess.StartAsync(files);

        // MFSSIA is on a closed port: get_policy and get_records fail because of the environment; an unknown source
        // and an incomplete signal are tool errors; a complete signal is accepted.
        var results = new[]
        {
            await server.CallAsync("get_policy", new JsonObject { ["medication"] = "Metformin" }),
            await server.CallAsync("get_records", new JsonObject { ["source_id"] = "lab-a" }),
            await server.CallAsync("get_records", new JsonObject { ["source_id"] = "nowhere" }),
            await server.CallAsync("submit_signal", new JsonObject { ["summary"] = "incomplete" }),
            await server.CallAsync("submit_signal", Signals.Complete()),
            await server.CallAsync("no_such_tool", new JsonObject()),
        };

        foreach (var result in results)
        {
            var structured = Assert.IsType<JsonObject>(result["structuredContent"]);
            var text = (string)result["content"]![0]!["text"]!;
            Assert.True(JsonNode.DeepEquals(structured, JsonNode.Parse(text)), text);
        }
        Assert.Equal([true, true, true, true, false, true], results.Select(r => r["isError"]?.GetValue<bool>() ?? false));
        await server.StopAsync();
        Assert.Empty(server.NonProtocolLines);
        Assert.Equal(2, files.Events("error").Count);
    }
}
