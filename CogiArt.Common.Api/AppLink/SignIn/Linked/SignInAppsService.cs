// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Wire;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// The other places the owner can open with the same sign-in, for the switcher: the apps the source names over the sealed channel, then
/// the source itself, whose origin comes from this app's own link and never from the answer. Without a link, with an older source, or
/// when nothing readable comes back, the list is empty and nobody is told. The list decides nothing about rights.
/// </summary>
/// <param name="links">The link row</param>
/// <param name="source">Asks the source</param>
/// <param name="cache">The last answer</param>
/// <param name="time">Bounds the call</param>
public sealed class SignInAppsService(SignInLinkReader links, AppLinkSourceClient source, SignInAppsCache cache, TimeProvider time)
{
    public async Task<SignInAppList> ReadAsync(CancellationToken cancellationToken)
    {
        if (links.Open(await links.ReadAsync(cancellationToken)) is not { } link)
        {
            return SignInAppList.Empty;
        }

        if (cache.Find(link.LinkId) is { } held)
        {
            return held;
        }

        var apps = await AskAsync(link, cancellationToken) is { } named ? Listed(link, named) : SignInAppList.Empty;
        cache.Keep(link.LinkId, apps);
        return apps;
    }

    private async Task<SignInAppList?> AskAsync(SignInActiveLink link, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(SignInLimits.CallTimeout, time);
        using var both = CancellationTokenSource.CreateLinkedTokenSource(limit.Token, cancellationToken);
        try
        {
            // As every question of the sign-in, this one is asked of this machine only.
            var fetched = await source.FetchSectionAsync(
                link.Address, link.Token, link.LinkId, link.Key, AppLinkProtocol.AppsSection, contentTag: null, thisMachineOnly: true, both.Token);
            return fetched.Answer is { State: AppLinkAnswerStates.Content, Content: { } content }
                ? JsonSerializer.Deserialize<SignInAppList>(content, AppLinkJson.Options)
                : null;
        }
        catch (Exception exception) when (exception is JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return null;
        }
    }

    private static SignInAppList Listed(SignInActiveLink link, SignInAppList named)
    {
        var loopbackHttp = SignInAppRules.AllowsLoopbackHttp(link.Address);
        var house = SignInAppRules.Clean(link.Name, null, link.Address, loopbackHttp) is { } own ? own with { Role = SignInAppRules.SourceRole } : null;
        var apps = (named.Apps ?? [])
            .Take(SignInAppRules.MaxApps)
            .Select(app => app is null ? null : SignInAppRules.Clean(app.Name, app.Role, app.Origin, loopbackHttp))
            .OfType<SignInAppEntry>()
            .Where(app => app.Origin != house?.Origin)
            .DistinctBy(app => app.Origin, StringComparer.Ordinal);
        return new SignInAppList([.. apps, .. house is null ? Array.Empty<SignInAppEntry>() : [house]]);
    }
}
