// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Preferences;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Preferences;

[TestFixture]
public class OwnerPreferenceServiceTests
{
    private static readonly DateTime Now = new(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc);

    private IOwnerPreferenceRepository _repository = null!;
    private IUiLanguageChangedHook _hook = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<IOwnerPreferenceRepository>();
        _hook = Substitute.For<IUiLanguageChangedHook>();
    }

    [Test]
    public async Task UpdateTheme_unknown_returns_false_and_stores_nothing()
    {
        var stored = await CreateService().UpdateThemeAsync(new OwnerThemeInput { Theme = "pink" }, CancellationToken.None);

        stored.ShouldBeFalse();
        await _repository.DidNotReceiveWithAnyArgs().SaveThemeAsync(default, default!, default, default);
    }

    [Test]
    public async Task UpdateTheme_known_stores_it_for_the_current_owner()
    {
        var stored = await CreateService().UpdateThemeAsync(new OwnerThemeInput { Theme = UiThemes.Dark }, CancellationToken.None);

        stored.ShouldBeTrue();
        await _repository.Received(1).SaveThemeAsync(SingleOwnerId.OwnerId, UiThemes.Dark, Now, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task UpdateLanguage_outside_SupportedUiLanguages_returns_false()
    {
        var stored = await CreateService([UiLanguages.De, UiLanguages.En])
            .UpdateUiLanguageAsync(new OwnerUiLanguageInput { Language = UiLanguages.Fr }, CancellationToken.None);

        stored.ShouldBeFalse();
        await _repository.DidNotReceiveWithAnyArgs().SaveUiLanguageAsync(default, default!, default, default);
        await _hook.DidNotReceiveWithAnyArgs().OnChangedAsync(default!, default, default);
    }

    [Test]
    public async Task UpdateLanguage_calls_hook_once_with_language_and_time()
    {
        var stored = await CreateService()
            .UpdateUiLanguageAsync(new OwnerUiLanguageInput { Language = UiLanguages.It }, CancellationToken.None);

        stored.ShouldBeTrue();
        await _repository.Received(1).SaveUiLanguageAsync(SingleOwnerId.OwnerId, UiLanguages.It, Now, Arg.Any<CancellationToken>());
        await _hook.Received(1).OnChangedAsync(UiLanguages.It, Now, Arg.Any<CancellationToken>());
    }

    private OwnerPreferenceService CreateService(IReadOnlyList<string>? supported = null)
    {
        var options = new CogiArtCommonOptions();
        if (supported is not null)
        {
            options.SupportedUiLanguages = supported;
        }

        var time = Substitute.For<TimeProvider>();
        time.GetUtcNow().Returns(new DateTimeOffset(Now));
        return new OwnerPreferenceService(_repository, new SingleOwnerId(), _hook, Options.Create(options), time);
    }
}
