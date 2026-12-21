// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Atrium;

/// <summary>
/// Speech settings an app takes from Atrium instead of its own configuration: the service address from the registry (never a built-in
/// default port) and the models installed for this app. There is no install key in Atrium mode: models are installed by Atrium.
/// </summary>
/// <param name="LocalSttUrl">Address of the shared speech service.</param>
/// <param name="Models">Speech models registered for the app.</param>
public sealed record AtriumSpeechSettings(string LocalSttUrl, IReadOnlyList<string> Models)
{
    public static AtriumSpeechSettings? For(AtriumRegistryDocument registry, string appId)
    {
        var app = registry.Apps.FirstOrDefault(entry => string.Equals(entry.Id, appId, StringComparison.Ordinal));
        return registry.Stt is null || app is null ? null : new AtriumSpeechSettings(registry.Stt.Url, app.Models);
    }
}
