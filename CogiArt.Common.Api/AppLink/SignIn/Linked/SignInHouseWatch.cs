// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Notices;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// The background round of an app with sessions of its own that tells its owner about the source
/// (<see cref="ISignInAppSessions.ReportsHouseChanges"/>): asks the status without a session, which keeps none alive at the source, notes
/// a silence of about an hour, and hands the app the open notices. Each stays open, with its id, until the app has stored it.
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
            answered = await AskAsync(link);
            if (contact.IsSilent(link.LinkId, answered))
            {
                await states.MarkSilentAsync(link.LinkId, link.Name, Now());
            }
        }

        await HandOverAsync(answered);
    }

    // Only a sealed answer counts: anything else may come from another program at that address.
    private async Task<bool> AskAsync(SignInActiveLink link)
    {
        var call = await keeper.AskAsync(
            link, null, new SignInStatusRequest { AttemptId = Guid.NewGuid(), Kind = SignInKinds.Text(SignInKind.Open) }, SignInKind.Open);
        return call is
        {
            TokenRefused: false, Result.Kind: SignInResultKind.Alive or SignInResultKind.Ended or SignInResultKind.Revoked,
        };
    }

    private async Task HandOverAsync(bool answered)
    {
        if (await states.ReadAsync() is not { } state)
        {
            return;
        }

        var house = state.HouseName ?? string.Empty;
        if (state.ChangeNoticeId is { } change
            && await notifier.TellAsync(change, OwnerSecurityNoticeKind.HouseCredentialsChanged, house, state.ChangeNoticeUtc))
        {
            await states.ChangeToldAsync(change);
        }

        if (state.SilentNoticeId is { } silent)
        {
            if (!await notifier.TellAsync(silent, OwnerSecurityNoticeKind.HouseUnreachable, house, state.SilentUtc))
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

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
