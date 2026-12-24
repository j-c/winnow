using Winnow.Core.Taste;
using Winnow.TestSupport;

namespace Winnow.Core.Tests.Taste;

/// <summary>The owner's part of the instructions (003 FR-023 to FR-025).</summary>
public class TasteDescriptionTests
{
    private readonly InMemoryTasteRepository _taste = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private TasteDescriptionService Service(string? defaultText = null) => new(_taste, TimeProvider.System, defaultText);

    [Fact]
    public async Task Until_the_owner_writes_one_the_default_counts_and_an_update_of_it_too()
    {
        var before = await Service().GetAsync(Ct);
        var updated = await Service("A better default.").GetAsync(Ct);

        Assert.Equal((TasteText.Default, true, false, null), (before.Text, before.IsDefault, before.DefaultChanged, before.UpdatedAt));
        Assert.Equal(TasteText.HashOf(TasteText.Default), before.Hash);
        Assert.Equal(("A better default.", true, false), (updated.Text, updated.IsDefault, updated.DefaultChanged));
    }

    [Fact]
    public async Task What_the_owner_wrote_stays_when_the_default_changes_and_they_are_told()
    {
        Assert.True(await Service("Old default.").SaveAsync("  I like proofs.\r\nAnd short ones. ", Ct));

        var same = await Service("Old default.").GetAsync(Ct);
        var after = await Service("New default.").GetAsync(Ct);

        Assert.Equal(("I like proofs.\nAnd short ones.", false, false), (same.Text, same.IsDefault, same.DefaultChanged));
        Assert.NotNull(same.UpdatedAt);
        Assert.Equal(("I like proofs.\nAnd short ones.", true, "New default."), (after.Text, after.DefaultChanged, after.DefaultText));

        // Saving again means that the new default has been seen.
        await Service("New default.").SaveAsync("I like proofs.", Ct);
        Assert.False((await Service("New default.").GetAsync(Ct)).DefaultChanged);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \r\n ")]
    public async Task An_empty_description_is_not_saved(string? text)
    {
        await Service().SaveAsync("Mine.", Ct);

        Assert.False(await Service().SaveAsync(text, Ct));

        Assert.Equal("Mine.", (await Service().GetAsync(Ct)).Text);
    }

    [Fact]
    public async Task The_limit_is_4000_characters_with_line_breaks_counted_once()
    {
        var lines = string.Join("\r\n", Enumerable.Repeat(new string('x', 99), 40)); // 3,999 with plain line breaks

        Assert.True(await Service().SaveAsync(lines, Ct));
        Assert.True(await Service().SaveAsync(new string('x', 4000), Ct));
        Assert.False(await Service().SaveAsync(new string('x', 4001), Ct));
    }

    [Fact]
    public async Task A_reset_brings_the_default_back()
    {
        await Service().SaveAsync("Mine.", Ct);

        await Service().ResetAsync(Ct);

        Assert.True((await Service().GetAsync(Ct)).IsDefault);
    }
}
