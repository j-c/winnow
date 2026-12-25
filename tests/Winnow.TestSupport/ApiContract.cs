using System.Text.RegularExpressions;
using YamlDotNet.Serialization;

namespace Winnow.TestSupport;

/// <summary>The one contract of the HTTP API: <c>specs/001-youtube-gist/contracts/openapi.yaml</c>.</summary>
public static class ApiContract
{
    private static readonly string[] Methods = ["get", "post", "put", "delete", "patch"];

    private static readonly Lazy<Dictionary<object, object>> All = new(() => (Dictionary<object, object>)new DeserializerBuilder().Build().Deserialize<object>(
        File.ReadAllText(Path.Combine(RepoPaths.Root, "specs", "001-youtube-gist", "contracts", "openapi.yaml"))));

    public static Dictionary<object, object> Document => All.Value;

    public static IReadOnlyList<ApiOperation> Operations { get; } =
    [
        .. from path in Child(Document, "paths")
           let item = (Dictionary<object, object>)path.Value
           from method in item.Where(m => Methods.Contains((string)m.Key))
           select new ApiOperation((string)path.Key, ((string)method.Key).ToUpperInvariant(), (Dictionary<object, object>)method.Value, item),
    ];

    public static Dictionary<object, object> Child(Dictionary<object, object> parent, string key) => (Dictionary<object, object>)parent[key];

    /// <summary>What a reference such as <c>#/components/schemas/Video</c> stands for, or the definition itself.</summary>
    public static Dictionary<object, object> Resolve(object definition)
    {
        var found = (Dictionary<object, object>)definition;
        while (found.TryGetValue("$ref", out var reference))
        {
            found = ((string)reference).Split('/').Skip(1).Aggregate(Document, Child);
        }

        return found;
    }
}

/// <summary>One documented operation.</summary>
public sealed class ApiOperation(string path, string method, Dictionary<object, object> definition, Dictionary<object, object> pathItem)
{
    private readonly Regex _pattern = new("^" + Regex.Replace(path, @"\{[^}]+\}", "[^/]+") + "$", RegexOptions.CultureInvariant);

    public string Path => path;

    public string Method => method;

    public Dictionary<object, object> Definition => definition;

    public string Id => (string)definition["operationId"];

    public IReadOnlyList<string> StatusCodes { get; } = [.. ApiContract.Child(definition, "responses").Keys.Cast<string>()];

    public IReadOnlyList<string> QueryParameters { get; } =
    [
        .. from owner in new[] { definition, pathItem }
           where owner.ContainsKey("parameters")
           from parameter in ((List<object>)owner["parameters"]).Select(ApiContract.Resolve)
           where (string)parameter["in"] == "query"
           select (string)parameter["name"],
    ];

    /// <summary>The fields of the JSON that is sent. None when nothing is.</summary>
    public IReadOnlyList<string> BodyFields { get; } =
        definition.TryGetValue("requestBody", out var body)
            ? [.. ApiContract.Child(ApiContract.Resolve(ApiContract.Child(ApiContract.Child(ApiContract.Resolve(body), "content"), "application/json")["schema"]), "properties").Keys.Cast<string>()]
            : [];

    public bool Answers(string requestMethod, string requestPath) => requestMethod == method && _pattern.IsMatch(requestPath);
}
