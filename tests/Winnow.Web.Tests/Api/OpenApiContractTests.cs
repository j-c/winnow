using System.Text.Json;
using Winnow.TestSupport;
using YamlDotNet.Serialization;

namespace Winnow.Web.Tests.Api;

/// <summary>
/// The OpenAPI document the app generates matches <c>specs/001-youtube-gist/contracts/openapi.yaml</c>: the same paths,
/// operations, status codes and schemas (FR-024, FR-025).
/// </summary>
public sealed class OpenApiContractTests : IDisposable
{
    private static readonly string[] Methods = ["get", "post", "put", "delete", "patch"];
    private readonly WinnowAppFactory _app = new();
    private JsonElement? _generated;
    private Dictionary<object, object>? _contract;

    public void Dispose() => _app.Dispose();

    private Dictionary<object, object> Contract()
    {
        if (_contract is null)
        {
            var yaml = File.ReadAllText(Path.Combine(RepoPaths.Root, "specs", "001-youtube-gist", "contracts", "openapi.yaml"));
            _contract = (Dictionary<object, object>)new DeserializerBuilder().Build().Deserialize<object>(yaml);
        }

        return _contract;
    }

    private async Task<JsonElement> GeneratedAsync()
    {
        if (_generated is null)
        {
            using var client = _app.CreateClient();
            var json = await client.GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
            _generated = JsonDocument.Parse(json).RootElement.Clone();
        }

        return _generated.Value;
    }

    private static Dictionary<object, object> Child(Dictionary<object, object> parent, string key) => (Dictionary<object, object>)parent[key];

    private static IEnumerable<(string Path, string Method, Dictionary<object, object> Operation)> ContractOperations(Dictionary<object, object> contract)
    {
        foreach (var (path, item) in Child(contract, "paths"))
        {
            foreach (var (method, operation) in (Dictionary<object, object>)item)
            {
                if (Methods.Contains((string)method))
                {
                    yield return ((string)path, (string)method, (Dictionary<object, object>)operation);
                }
            }
        }
    }

    [Fact]
    public async Task Every_path_and_operation_of_the_contract_is_served_with_the_same_operation_id()
    {
        var generated = await GeneratedAsync();

        foreach (var (path, method, operation) in ContractOperations(Contract()))
        {
            if (path == "/healthz")
            {
                continue; // a plain endpoint, covered by HealthTests
            }

            Assert.True(generated.GetProperty("paths").TryGetProperty(path, out var pathItem), $"{path} is missing from the generated document.");
            Assert.True(pathItem.TryGetProperty(method, out var generatedOperation), $"{method.ToUpperInvariant()} {path} is missing.");
            Assert.Equal((string)operation["operationId"], generatedOperation.GetProperty("operationId").GetString());
        }
    }

    [Fact]
    public async Task The_generated_api_has_no_operations_the_contract_lacks()
    {
        var generated = await GeneratedAsync();
        var expected = ContractOperations(Contract()).Select(o => $"{o.Method} {o.Path}").ToHashSet();

        foreach (var path in generated.GetProperty("paths").EnumerateObject().Where(p => p.Name.StartsWith("/api/", StringComparison.Ordinal)))
        {
            foreach (var operation in path.Value.EnumerateObject().Where(o => Methods.Contains(o.Name)))
            {
                Assert.Contains($"{operation.Name} {path.Name}", expected);
            }
        }
    }

    [Fact]
    public async Task Every_status_code_of_the_contract_is_declared_for_its_operation()
    {
        var generated = await GeneratedAsync();

        foreach (var (path, method, operation) in ContractOperations(Contract()))
        {
            if (path == "/healthz")
            {
                continue;
            }

            var declared = generated.GetProperty("paths").GetProperty(path).GetProperty(method).GetProperty("responses").EnumerateObject().Select(r => r.Name).ToHashSet();
            foreach (var code in Child(operation, "responses").Keys.Cast<string>())
            {
                Assert.True(declared.Contains(code), $"{method.ToUpperInvariant()} {path} does not declare {code}.");
            }
        }
    }

    [Fact]
    public async Task Every_schema_of_the_contract_exists_with_its_properties()
    {
        var generated = await GeneratedAsync();
        var schemas = generated.GetProperty("components").GetProperty("schemas");
        var contractSchemas = Child(Child(Contract(), "components"), "schemas");

        foreach (var (name, definition) in contractSchemas)
        {
            var schemaName = (string)name;
            var contractDefinition = (Dictionary<object, object>)definition;
            if (contractDefinition.ContainsKey("enum"))
            {
                continue; // enumerations travel as strings; their values are asserted in ItemsApiTests
            }

            Assert.True(schemas.TryGetProperty(schemaName, out var schema), $"Schema {schemaName} is missing.");
            var generatedProperties = schema.TryGetProperty("properties", out var props) ? props.EnumerateObject().Select(p => p.Name).ToHashSet() : [];
            foreach (var property in PropertiesOf(contractDefinition, contractSchemas))
            {
                Assert.True(generatedProperties.Contains(property), $"Schema {schemaName} lacks property {property}.");
            }
        }
    }

    [Fact]
    public async Task The_required_properties_of_the_contract_are_required_in_the_generated_schemas()
    {
        var generated = await GeneratedAsync();
        var schemas = generated.GetProperty("components").GetProperty("schemas");

        foreach (var name in new[] { "ItemSummary", "SubmitResult", "Failure", "Video", "KeyPoint", "Gist", "Transcript" })
        {
            var required = Child(Child(Child(Contract(), "components"), "schemas"), name)["required"] is List<object> list ? list.Cast<string>() : [];
            var generatedRequired = schemas.GetProperty(name).TryGetProperty("required", out var r) ? r.EnumerateArray().Select(e => e.GetString()!).ToHashSet() : [];
            foreach (var property in required)
            {
                Assert.True(generatedRequired.Contains(property), $"{name}.{property} should be required.");
            }
        }
    }

    private static IEnumerable<string> PropertiesOf(Dictionary<object, object> definition, Dictionary<object, object> all)
    {
        if (definition.TryGetValue("properties", out var props))
        {
            foreach (var key in ((Dictionary<object, object>)props).Keys)
            {
                yield return (string)key;
            }
        }

        if (definition.TryGetValue("allOf", out var parts))
        {
            foreach (var part in (List<object>)parts)
            {
                var partDefinition = (Dictionary<object, object>)part;
                if (partDefinition.TryGetValue("$ref", out var reference))
                {
                    partDefinition = (Dictionary<object, object>)all[((string)reference).Split('/')[^1]];
                }

                foreach (var key in PropertiesOf(partDefinition, all))
                {
                    yield return key;
                }
            }
        }
    }
}
