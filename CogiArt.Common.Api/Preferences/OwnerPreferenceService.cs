// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Preferences;

/// <summary>
/// Reads and stores the current owner's colour theme and UI language. A theme outside <see cref="UiThemes.All"/> and a language the
/// app does not support (<see cref="CogiArtCommonOptions.SupportedUiLanguages"/>) are refused and nothing is stored; a stored language
/// is handed to the app's <see cref="IUiLanguageChangedHook"/>.
/// </summary>
/// <param name="preferences">Stores the values</param>
/// <param name="owner">Names the owner of the request</param>
/// <param name="languageChanged">Lets the app's own data follow a new UI language</param>
/// <param name="options">The languages the app supports</param>
/// <param name="time">Names the time of a change</param>
public sealed class OwnerPreferenceService(
    IOwnerPreferenceRepository preferences,
    ICurrentOwnerId owner,
    IUiLanguageChangedHook languageChanged,
    IOptions<CogiArtCommonOptions> options,
    TimeProvider time)
{
    public async Task<OwnerPreferencesSummary> GetAsync(CancellationToken cancellationToken)
    {
        var stored = await preferences.FindAsync(owner.Value, cancellationToken);
        return new OwnerPreferencesSummary(stored?.Theme, stored?.UiLanguage);
    }

    public async Task<bool> UpdateThemeAsync(OwnerThemeInput input, CancellationToken cancellationToken)
    {
        if (!UiThemes.IsAllowed(input.Theme))
        {
            return false;
        }

        await preferences.SaveThemeAsync(owner.Value, input.Theme!, time.GetUtcNow().UtcDateTime, cancellationToken);
        return true;
    }

    public async Task<bool> UpdateUiLanguageAsync(OwnerUiLanguageInput input, CancellationToken cancellationToken)
    {
        var language = input.Language;
        if (language is null || !options.Value.SupportedUiLanguages.Contains(language, StringComparer.Ordinal)
            || !UiLanguages.All.Contains(language, StringComparer.Ordinal))
        {
            return false;
        }

        var now = time.GetUtcNow().UtcDateTime;
        await preferences.SaveUiLanguageAsync(owner.Value, language, now, cancellationToken);
        await languageChanged.OnChangedAsync(language, now, cancellationToken);
        return true;
    }
}
