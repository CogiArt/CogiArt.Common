// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core;

/// <summary>
/// Called after the owner's UI language was stored, so the including app can let its own data follow (for example the language of
/// generated texts). The default does nothing.
/// </summary>
public interface IUiLanguageChangedHook
{
    Task OnChangedAsync(string language, DateTime changedUtc, CancellationToken cancellationToken);
}
