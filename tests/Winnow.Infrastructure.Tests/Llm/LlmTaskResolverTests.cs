using Microsoft.Extensions.Options;
using Winnow.Infrastructure.Configuration;
using Winnow.Infrastructure.Llm;

namespace Winnow.Infrastructure.Tests.Llm;

public sealed class LlmTaskResolverTests
{
    private static LlmTaskResolver Resolver(bool withSectionTask)
    {
        var options = new LlmOptions();
        options.Providers["a"] = new LlmProviderOptions { Type = "anthropic" };
        options.Providers["b"] = new LlmProviderOptions { Type = "openai-compatible", BaseUrl = "http://b/v1" };
        options.Tasks["gist"] = new LlmTaskOptions { Provider = "a", Model = "big", InputTokenLimit = 200_000, MaxOutputTokens = 3000 };
        if (withSectionTask)
        {
            options.Tasks["section-summary"] = new LlmTaskOptions { Provider = "b", Model = "small", InputTokenLimit = 8_000, MaxOutputTokens = 800 };
        }

        return new LlmTaskResolver(Options.Create(options));
    }

    [Theory]
    [InlineData("verdict")]
    [InlineData("additions")]
    [InlineData("tags")]
    public void The_steps_after_the_gist_use_their_own_settings_or_those_of_the_gist(string task)
    {
        Assert.Equal("big", Resolver(withSectionTask: false).Get(task).Model);

        var options = new LlmOptions();
        options.Providers["a"] = new LlmProviderOptions { Type = LlmProviderOptions.Anthropic };
        options.Tasks["gist"] = new LlmTaskOptions { Provider = "a", Model = "big", InputTokenLimit = 200_000 };
        options.Tasks[task] = new LlmTaskOptions { Provider = "a", Model = "own", InputTokenLimit = 9_000, MaxOutputTokens = 900 };
        var info = new LlmTaskResolver(Options.Create(options)).Get(task);

        Assert.Equal(("own", 9_000, 900), (info.Model, info.InputTokenLimit, info.MaxOutputTokens));
    }

    [Fact]
    public void A_gist_with_its_additions_fits_the_default_output_limit()
    {
        Assert.Equal(4_000, new LlmTaskOptions().MaxOutputTokens);
    }

    [Fact]
    public void A_configured_task_resolves_to_its_provider_model_and_limits()
    {
        var info = Resolver(withSectionTask: true).Get("section-summary");

        Assert.Equal(("b", "small", 8_000, 800), (info.Provider, info.Model, info.InputTokenLimit, info.MaxOutputTokens));
    }

    [Fact]
    public void Section_summary_falls_back_to_the_gist_task()
    {
        var info = Resolver(withSectionTask: false).Get("section-summary");

        Assert.Equal(("a", "big", 200_000, 3000), (info.Provider, info.Model, info.InputTokenLimit, info.MaxOutputTokens));
    }

    [Fact]
    public void Task_names_are_not_case_sensitive()
    {
        Assert.Equal("big", Resolver(false).Get("GIST").Model);
    }

    [Fact]
    public void An_unknown_task_is_an_error()
    {
        Assert.Throws<ArgumentException>(() => Resolver(true).Get("translate"));
    }

    [Fact]
    public void The_provider_options_come_with_the_task()
    {
        var (provider, task) = Resolver(true).Resolve("section-summary");

        Assert.Equal("openai-compatible", provider.Type);
        Assert.Equal("small", task.Model);
    }
}
