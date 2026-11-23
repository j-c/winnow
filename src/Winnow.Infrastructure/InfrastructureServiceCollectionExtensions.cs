using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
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
        services.TryAddSingleton<ItemProcessor>();
        services.TryAddSingleton<IItemProcessor>(sp => sp.GetRequiredService<ItemProcessor>());
        services.TryAddSingleton<SubmissionService>();

        services.AddSingleton<IHostedService>(sp => new ProcessingWorker(
            "worker-1",
            sp.GetRequiredService<IItemQueue>(),
            sp.GetRequiredService<IItemProcessor>(),
            sp.GetRequiredService<IProcessingSignal>(),
            sp.GetRequiredService<WinnowOptions>(),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<ILogger<ProcessingWorker>>()));
        return services;
    }
}
