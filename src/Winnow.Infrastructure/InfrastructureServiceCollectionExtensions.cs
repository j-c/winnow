using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Llm;
using Winnow.Core.Search;
using Winnow.Core.Tags;
using Winnow.Core.Taste;
using Winnow.Infrastructure.Configuration;
using Winnow.Infrastructure.Llm;
using Winnow.Infrastructure.Processing;
using Winnow.Infrastructure.YouTube;

namespace Winnow.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>Everything between a pasted link and a stored gist: captions, model, pipeline, queue worker, live events.</summary>
    public static IServiceCollection AddWinnowProcessing(this IServiceCollection services)
    {
        services.AddWinnowLlm();
        services.TryAddSingleton<ICaptionSource, YtDlpCaptionSource>();
        services.AddHostedService<YtDlpVersionLogger>();
        services.TryAddSingleton<IItemEvents, InProcessItemEvents>();
        services.TryAddSingleton<IProcessingSignal, ProcessingSignal>();

        services.TryAddSingleton(sp =>
        {
            var winnow = sp.GetRequiredService<WinnowOptions>();
            var llm = sp.GetRequiredService<IOptions<LlmOptions>>().Value;
            return new GistPipelineSettings(winnow.GistLanguage, winnow.TimestampToleranceSeconds, llm.CharsPerToken);
        });
        services.TryAddSingleton(sp => new ItemProcessorSettings(sp.GetRequiredService<WinnowOptions>().MinimumSpokenWords));
        services.TryAddSingleton<GistPipeline>();
        services.TryAddSingleton<AdditionsWriter>();
        services.TryAddSingleton<VerdictMaker>();
        services.TryAddSingleton(sp => new SuggestionSettings(SuggestionSettings.DefaultRetryDelays, sp.GetRequiredService<WinnowOptions>().RatingLimit));
        services.TryAddSingleton(sp => new TasteDescriptionService(sp.GetRequiredService<ITasteRepository>(), sp.GetRequiredService<TimeProvider>()));
        services.TryAddSingleton<SuggestionService>();
        services.TryAddSingleton<TagMaker>();
        services.TryAddSingleton(new TagSettings(ProviderRetry.DefaultDelays));
        services.TryAddSingleton<TagService>();
        services.TryAddSingleton<RatingService>();
        services.TryAddSingleton<TasteExport>();
        services.TryAddSingleton<CheckPlanner>();
        services.TryAddSingleton<TasteCheckRunner>();
        services.AddHostedService(sp => sp.GetRequiredService<TasteCheckRunner>());
        services.TryAddSingleton<Reprocessor>();
        services.TryAddSingleton<ReprocessService>();
        services.TryAddSingleton<ItemProcessor>();
        services.TryAddSingleton<IItemProcessor>(sp => sp.GetRequiredService<ItemProcessor>());
        services.TryAddSingleton<SubmissionService>();
        services.TryAddSingleton<RetryService>();
        services.TryAddSingleton<ProcessingCancellationRegistry>();
        services.TryAddSingleton<IProcessingCancellation>(sp => sp.GetRequiredService<ProcessingCancellationRegistry>());
        services.TryAddSingleton<DeleteService>();
        services.TryAddSingleton<LibrarySearch>();
        services.AddHostedService<SearchWarmUp>();

        services.AddSingleton<IHostedService>(sp => new ProcessingHost(
            sp.GetRequiredService<IItemQueue>(),
            sp.GetRequiredService<IItemProcessor>(),
            sp.GetRequiredService<IProcessingSignal>(),
            sp.GetRequiredService<IItemEvents>(),
            sp.GetRequiredService<WinnowOptions>(),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<ILoggerFactory>(),
            sp.GetRequiredService<ProcessingCancellationRegistry>()));
        return services;
    }
}
