using Winnow.Web.Api.Contracts;

namespace Winnow.Web.Api;

public static class OpenApiSetup
{
    /// <summary>The events of the live stream have different data, which the generated document cannot see in the endpoint's code.</summary>
    private static readonly Type[] EventData = [typeof(Ready), typeof(DeletedItem), typeof(CheckProgress)];

    public static IServiceCollection AddWinnowOpenApi(this IServiceCollection services) =>
        services.AddOpenApi(options => options.AddDocumentTransformer(async (document, context, ct) =>
        {
            foreach (var type in EventData)
            {
                document.AddComponent(type.Name, await context.GetOrCreateSchemaAsync(type, null, ct));
            }
        }));
}
