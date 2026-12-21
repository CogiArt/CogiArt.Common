// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Preferences;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

[TestFixture]
[NonParallelizable]
public class OwnerPreferenceRepositoryTests
{
    private const int OwnerId = 1;
    private static readonly DateTime Now = new(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task SaveTheme_then_SaveLanguage_keeps_both()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new OwnerPreferenceRepository<TestDbContext>(context);
            await repository.SaveThemeAsync(OwnerId, UiThemes.Dark, Now, CancellationToken.None);
            await repository.SaveUiLanguageAsync(OwnerId, UiLanguages.Fr, Now, CancellationToken.None);
        }

        var stored = await Find();
        stored.ShouldNotBeNull();
        stored.Theme.ShouldBe(UiThemes.Dark);
        stored.UiLanguage.ShouldBe(UiLanguages.Fr);
    }

    [Test]
    public async Task Parallel_first_saves_keep_both_values()
    {
        await using var themeContext = TestDatabase.CreateContext();
        await using var languageContext = TestDatabase.CreateContext();

        await Task.WhenAll(
            new OwnerPreferenceRepository<TestDbContext>(themeContext).SaveThemeAsync(OwnerId, UiThemes.Warm, Now, CancellationToken.None),
            new OwnerPreferenceRepository<TestDbContext>(languageContext).SaveUiLanguageAsync(OwnerId, UiLanguages.De, Now, CancellationToken.None));

        var stored = await Find();
        stored.ShouldNotBeNull();
        stored.Theme.ShouldBe(UiThemes.Warm);
        stored.UiLanguage.ShouldBe(UiLanguages.De);
    }

    private static async Task<OwnerPreference?> Find()
    {
        await using var context = TestDatabase.CreateContext();
        return await new OwnerPreferenceRepository<TestDbContext>(context).FindAsync(OwnerId, CancellationToken.None);
    }
}
