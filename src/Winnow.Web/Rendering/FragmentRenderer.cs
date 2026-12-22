using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Winnow.Web.Components;

namespace Winnow.Web.Rendering;

/// <summary>
/// Renders Razor components to HTML outside a page, so the same markup serves the item page, the status
/// endpoint and the live event stream (research R8).
/// </summary>
public sealed class FragmentRenderer(IServiceProvider services, ILoggerFactory loggers)
{
    public Task<string> RenderItemAsync(ItemView view) =>
        RenderAsync<ItemFragment>(new Dictionary<string, object?> { [nameof(ItemFragment.View)] = view });

    public Task<string> RenderRowAsync(ItemView view) =>
        RenderAsync<ItemRow>(new Dictionary<string, object?> { [nameof(ItemRow.View)] = view });

    /// <summary>The suggestion with the owner's rating, without the rest of the gist: redrawn when the owner rates.</summary>
    public Task<string> RenderVerdictAsync(ItemView view) =>
        RenderAsync<VerdictView>(new Dictionary<string, object?>
        {
            [nameof(VerdictView.Item)] = view.Item,
            [nameof(VerdictView.Gist)] = view.Gist,
            [nameof(VerdictView.Suggestion)] = view.Suggestion,
            [nameof(VerdictView.Rating)] = view.Rating,
        });

    /// <summary>The check of the owner's taste, for its live progress.</summary>
    public Task<string> RenderCheckAsync(TasteCheckView view) =>
        RenderAsync<CheckFragment>(new Dictionary<string, object?> { [nameof(CheckFragment.View)] = view });

    public Task<string> RenderTranscriptAsync(ItemView view) =>
        RenderAsync<TranscriptView>(new Dictionary<string, object?>
        {
            [nameof(TranscriptView.Item)] = view.Item,
            [nameof(TranscriptView.Transcript)] = view.Item.Status == Winnow.Core.Items.ItemStatus.Done ? view.Transcript : null,
        });

    private async Task<string> RenderAsync<T>(Dictionary<string, object?> parameters)
        where T : IComponent
    {
        await using var renderer = new HtmlRenderer(services, loggers);
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters));
            return output.ToHtmlString();
        });
    }
}
