// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core;

/// <summary>
/// The default <see cref="IUiLanguageChangedHook"/>: nothing follows the UI language.
/// </summary>
public sealed class NoUiLanguageChangedHook : IUiLanguageChangedHook
{
    public Task OnChangedAsync(string language, DateTime changedUtc, CancellationToken cancellationToken) => Task.CompletedTask;
}
