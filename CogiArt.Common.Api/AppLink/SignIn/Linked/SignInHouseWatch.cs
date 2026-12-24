// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Notices;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// The background round of an app with sessions of its own that tells its owner about the source
/// (<see cref="ISignInAppSessions.ReportsHouseChanges"/>): asks the status without a session, which keeps none alive at the source, notes
/// a silence of about an hour, and hands the app the open notices, also without a link. Each stays open, with its id, until the app has
/// stored it.
/// </summary>
/// <param name="app">The app's sessions</param>
/// <param name="links">The link row</param>
/// <param name="keeper">Asks the source and applies the answer</param>
/// <param name="states">The number of the credentials and the open notices</param>
/// <param name="contact">Counts the unanswered questions</param>
/// <param name="notifier">Hands a notice to the app</param>
/// <param name="time">The clock</param>
public sealed class SignInHouseWatch(
    ISignInAppSessions app,
    SignInLinkReader links,
    SignInSessionKeeper keeper,
    ISignInOwnSignOutRepository states,
    SignInHouseContact contact,
    OwnerSecurityNotifier notifier,
    TimeProvider time)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        if (!app.ReportsHouseChanges)
        {
            return;
        }

        var answered = false;
        if (await keeper.UsableAsync(await links.ReadAsync(cancellationToken), cancellationToken) is { } link)
        {
            var silence = await AskAsync(link);
            answered = silence is null;
            if (contact.IsSilent(link.LinkId, answered) && silence is { } kind)
            {
                await states.MarkSilentAsync(link.LinkId, link.Name, kind, Now());
            }
        }

        await HandOverAsync(answered);
    }

    // Only a sealed answer counts: anything else may come from another program at that address. An answer that no longer names the number
    // of the credentials does not count either: a source in foreign hands could hide a change that way.
    private async Task<OwnerSecurityNoticeKind?> AskAsync(SignInActiveLink link)
    {
        var call = await keeper.AskAsync(
            link, null, new SignInStatusRequest { AttemptId = Guid.NewGuid(), Kind = SignInKinds.Text(SignInKind.Open) }, SignInKind.Open);
        return call switch
        {
            { TokenRefused: false, Result.Kind: SignInResultKind.Revoked } => null,
            { TokenRefused: false, Result.Kind: SignInResultKind.Alive or SignInResultKind.Ended } =>
                call.Result.CredentialVersion is null && await states.ReadAsync() is { CredentialVersion: not null } state
                && state.LinkId == link.LinkId
                    ? OwnerSecurityNoticeKind.HouseCredentialsNotNamed
                    : null,
            _ => OwnerSecurityNoticeKind.HouseUnreachable,
        };
    }

    private async Task HandOverAsync(bool answered)
    {
        if (await states.ReadAsync() is not { } state)
        {
            return;
        }

        if (state.ChangeNoticeId is { } change && await MayTellChangeAsync(change, state)
            && await notifier.TellAsync(
                change, OwnerSecurityNoticeKind.HouseCredentialsChanged, state.ChangeHouseName ?? string.Empty, state.ChangeNoticeUtc))
        {
            await states.ChangeToldAsync(change);
        }

        if (state.EndedNoticeId is { } ended
            && await notifier.TellAsync(
                ended, OwnerSecurityNoticeKind.HouseLinkEnded, state.EndedHouseName ?? string.Empty, state.EndedNoticeUtc))
        {
            await states.EndToldAsync(ended);
        }

        var house = state.SilentHouseName ?? string.Empty;
        if (state.SilentNoticeId is { } silent)
        {
            if (!await notifier.TellAsync(silent, state.SilentKind ?? OwnerSecurityNoticeKind.HouseUnreachable, house, state.SilentUtc))
            {
                return;
            }

            await states.SilenceToldAsync(silent);
        }

        if (answered && state.BackNoticeId is { } back
            && await notifier.TellAsync(back, OwnerSecurityNoticeKind.HouseReachableAgain, house))
        {
            await states.BackToldAsync(back);
        }
    }

    // A notice handed over before is repeated at once. The first hand-over is noted before it, so also one the app stored too late counts.
    private async Task<bool> MayTellChangeAsync(Guid change, SignInOwnSignOutState state)
    {
        if (state.ChangeTriedUtc is not { } tried)
        {
            return await states.ChangeTriedAsync(change, Now());
        }

        return tried >= state.ChangeNoticeUtc
            || (!SignInLimits.IsWithin(tried, Now(), SignInLimits.HouseChangePause) && await states.ChangeTriedAsync(change, Now()));
    }

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
