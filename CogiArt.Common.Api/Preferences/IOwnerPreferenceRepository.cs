// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Preferences;

public interface IOwnerPreferenceRepository
{
    Task<OwnerPreference?> FindAsync(int ownerId, CancellationToken cancellationToken);

    Task SaveThemeAsync(int ownerId, string theme, DateTime updatedUtc, CancellationToken cancellationToken);

    Task SaveUiLanguageAsync(int ownerId, string uiLanguage, DateTime updatedUtc, CancellationToken cancellationToken);
}
