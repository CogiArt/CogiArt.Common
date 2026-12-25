// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.LocalApps;
using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Notices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// The pairing root does on this machine: exchange and apply in one step, then the link is attested as one of this server. An own
/// provider is not replaced without the owner's consent on the card. With
/// <c>Auth.SignInAtHouse</c> the owner is marked as coming from the house and every session ends. No route calls it.
/// </summary>
/// <param name="store">The link row</param>
/// <param name="client">The exchange with the source</param>
/// <param name="protector">Protects the link's secrets</param>
/// <param name="gate">One write of the link at a time</param>
/// <param name="options">The AppLink, Auth and hosting settings</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives what happened, without any secret</param>
/// <param name="linked">The linked side, in an app that takes over the source's settings</param>
/// <param name="owners">The library's owner, in an app with the Auth area</param>
/// <param name="sessions">The library's sessions, in an app with the Auth area</param>
/// <param name="keeper">The sign-in's sessions, where the sign-in is registered</param>
/// <param name="links">Opens the stored link, where the sign-in is registered</param>
/// <param name="signIn">The sign-in calls, where the sign-in is registered</param>
/// <param name="derivedSessions">The sessions that came from the house, where the sign-in is registered</param>
/// <param name="derivedRows">Their rows, where the sign-in is registered</param>
/// <param name="emergencyLinks">The emergency links, where the sign-in is registered</param>
/// <param name="localState">Tells the other apps of this computer that the owner now comes from the house</param>
/// <param name="notifier">Tells the owner, in an app that takes notices</param>
public sealed class AppLinkPairingService(
    IAppLinkLinkedStore store,
    AppLinkSourceClient client,
    AppLinkSecretProtector protector,
    AppLinkGate gate,
    IOptions<CogiArtCommonOptions> options,
    TimeProvider time,
    ILogger<AppLinkPairingService> logger,
    AppLinkLinkedService? linked = null,
    IOwnerAccountRepository? owners = null,
    IOwnerSessionRepository? sessions = null,
    SignInSessionKeeper? keeper = null,
    SignInLinkReader? links = null,
    SignInSourceClient? signIn = null,
    ISignInLinkedSessions? derivedSessions = null,
    ISignInLinkedRepository? derivedRows = null,
    IEmergencyLinkRepository? emergencyLinks = null,
    LocalAppStateFile? localState = null,
    OwnerSecurityNotifier? notifier = null)
{
    /// <param name="codeText">The code of the house's pairing offer</param>
    public async Task<AppLinkPairingOutcome> PairAsync(string codeText, CancellationToken cancellationToken)
    {
        var common = options.Value;
        if (common.AppLink.ReturnOriginFor(common.Hosting) is null)
        {
            return AppLinkPairingOutcome.NoReturnOrigin;
        }

        // Before the code is used up: the link could not be written.
        if (await store.HasPendingMigrationsAsync(cancellationToken) || !await store.KnowsAttestationAsync(cancellationToken))
        {
            return AppLinkPairingOutcome.NotUpgraded;
        }

        var connected = linked is null
            ? await ConnectAsync(codeText, cancellationToken)
            : await linked.ConnectAsync(codeText, replace: true, cancellationToken);
        if (connected.Outcome != AppLinkOutcome.Done)
        {
            return OutcomeOf(connected);
        }

        if (!await AttestAsync(connected.LinkId, cancellationToken))
        {
            return AppLinkPairingOutcome.ChangedMeanwhile;
        }

        var applied = linked is null || await linked.ApplyWithoutConsentAsync(cancellationToken) == AppLinkOutcome.Done;
        var paired = await store.ReadAsync(cancellationToken);
        if (paired?.LinkId != connected.LinkId)
        {
            return AppLinkPairingOutcome.ChangedMeanwhile;
        }

        if (!applied)
        {
            await linked!.DisconnectAsync(CancellationToken.None);
            return AppLinkPairingOutcome.NotApplied;
        }

        await MarkHouseOwnerAsync();
        if (notifier is not null)
        {
            await notifier.TellAsync(paired.LinkId, OwnerSecurityNoticeKind.ConnectedToHouse, paired.SourceName);
        }

        await AskHouseAsync(cancellationToken);
        logger.LogInformation("Paired with the house by root");
        return AppLinkPairingOutcome.Paired;
    }

    /// <summary>
    /// After data was restored from a backup, before the app starts: what root attested about the link no longer holds, the app is
    /// paired again. The emergency links and their sessions end too.
    /// </summary>
    /// <returns>False on a database from before the attested link, which has nothing to forget</returns>
    public async Task<bool> ForgetSameServerAsync(CancellationToken cancellationToken)
    {
        // A restore asks before the start, when the column may still be missing.
        if (!await store.KnowsAttestationAsync(cancellationToken))
        {
            return false;
        }

        using var lease = await gate.EnterAsync(cancellationToken);
        if (await store.OpenAsync(cancellationToken) is { } source)
        {
            source.SameServerLinkId = null;
            await store.SaveAsync(cancellationToken);
        }

        // The restored sessions that came from the house go with it.
        if (derivedSessions is not null && derivedRows is not null)
        {
            await derivedSessions.RevokeDerivedAsync();
            await derivedRows.RemoveDerivedRowsAsync(null);
        }

        // The backup may be from before their table.
        if (emergencyLinks is not null && await emergencyLinks.IsReadyAsync(cancellationToken))
        {
            await emergencyLinks.RevokeAllAsync(time.GetUtcNow().UtcDateTime);
        }

        return true;
    }

    /// <summary>Whether this app holds a link that root attested as one of this server and that nothing here ended.</summary>
    public async Task<bool> IsPairedAsync(CancellationToken cancellationToken) =>
        await store.ReadAsync(cancellationToken) is { State: AppLinkLinkState.Active } source && source.SameServerLinkId == source.LinkId;

    /// <summary>As <see cref="IsPairedAsync"/>, also before the settings of the house were taken over.</summary>
    public async Task<bool> HoldsHouseLinkAsync(CancellationToken cancellationToken) =>
        await store.ReadAsync(cancellationToken) is { State: AppLinkLinkState.Preview or AppLinkLinkState.Active } source
        && source.SameServerLinkId == source.LinkId;

    /// <summary>Asks the house whether the link holds. Nothing is stored or ended here: the running app does that itself.</summary>
    public async Task<AppLinkHouseAnswer> AskNowAsync(CancellationToken cancellationToken)
    {
        if (signIn is null || await UsableLinkAsync(cancellationToken) is not { } active)
        {
            return AppLinkHouseAnswer.None;
        }

        return await signIn.StatusAsync(active, Question(), SignInKind.Open) switch
        {
            { TokenRefused: true } or { Result.Kind: SignInResultKind.Ended or SignInResultKind.Revoked } => AppLinkHouseAnswer.Ended,
            { Result.Kind: SignInResultKind.Alive } => AppLinkHouseAnswer.Holds,
            _ => AppLinkHouseAnswer.Unreachable,
        };
    }

    // An app without copied settings: the link is all there is.
    private async Task<AppLinkConnectResult> ConnectAsync(string codeText, CancellationToken cancellationToken)
    {
        var common = options.Value;
        var code = AppLinkCodeExchange.Read(codeText, common.Hosting.IsServer);
        if (code is null)
        {
            return new AppLinkConnectResult(AppLinkOutcome.CodeNotValid);
        }

        using var lease = await gate.EnterAsync(cancellationToken);
        var exchanged = await AppLinkCodeExchange.RunAsync(client, code, common, pairing: true, cancellationToken);
        if (exchanged.Grant is not { } grant)
        {
            return new AppLinkConnectResult(
                AppLinkCodeExchange.OutcomeOf(exchanged.Problem), ReturnOriginDiffers: exchanged.ReturnOriginDiffers);
        }

        var existing = await store.OpenAsync(cancellationToken);
        var source = existing ?? new AppLinkSource { Id = AppLinkSource.SingleId };
        AppLinkSourceRow.Fill(source, grant, code, protector, time.GetUtcNow().UtcDateTime, pairedByRoot: true);
        source.State = AppLinkLinkState.Active;
        if (existing is null)
        {
            store.Add(source);
        }

        try
        {
            await store.SaveAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (AppLinkRowConflict.Is(exception))
        {
            return new AppLinkConnectResult(AppLinkOutcome.Busy);
        }

        return new AppLinkConnectResult(AppLinkOutcome.Done, source.LinkId);
    }

    // Only the link this pairing received: what another connect wrote meanwhile is never attested.
    private async Task<bool> AttestAsync(Guid linkId, CancellationToken cancellationToken)
    {
        using var lease = await gate.EnterAsync(cancellationToken);
        if (await store.OpenAsync(cancellationToken) is not { } source || source.LinkId != linkId)
        {
            return false;
        }

        source.SameServerLinkId = linkId;
        try
        {
            await store.SaveAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    // Only with the setting: a mark without it closes the door of an app that keeps its own sign-in.
    private async Task MarkHouseOwnerAsync()
    {
        var auth = options.Value.Auth;
        if (!auth.Enabled || !auth.SignInAtHouse || owners is null || sessions is null)
        {
            return;
        }

        var now = time.GetUtcNow().UtcDateTime;
        await using (var transaction = await store.BeginTransactionAsync(CancellationToken.None))
        {
            await owners.MarkSignInAtHouseAsync(now);
            await sessions.RevokeOthersAsync(null, now);
            await transaction.CommitAsync(CancellationToken.None);
        }

        if (localState is not null)
        {
            await localState.RefreshAsync();
        }
    }

    // Asked once, so that nothing changed at the house falls between the pairing and the first question.
    private async Task AskHouseAsync(CancellationToken cancellationToken)
    {
        if (await UsableLinkAsync(cancellationToken) is { } active)
        {
            await keeper!.AskAsync(active, null, Question(), SignInKind.Open);
        }
    }

    private async Task<SignInActiveLink?> UsableLinkAsync(CancellationToken cancellationToken) =>
        keeper is null || links is null
            ? null
            : await keeper.UsableAsync(await links.ReadAsync(cancellationToken), cancellationToken);

    private static SignInStatusRequest Question() => new() { AttemptId = Guid.NewGuid(), Kind = SignInKinds.Text(SignInKind.Open) };

    private static AppLinkPairingOutcome OutcomeOf(AppLinkConnectResult connected) => connected switch
    {
        { ReturnOriginDiffers: true } => AppLinkPairingOutcome.ReturnOriginDiffers,
        { Outcome: AppLinkOutcome.CodeNotValid } => AppLinkPairingOutcome.CodeNotValid,
        { Outcome: AppLinkOutcome.CodeRefused } => AppLinkPairingOutcome.CodeRefused,
        { Outcome: AppLinkOutcome.SourceUnreachable } => AppLinkPairingOutcome.SourceUnreachable,
        { Outcome: AppLinkOutcome.Busy } => AppLinkPairingOutcome.ChangedMeanwhile,
        _ => AppLinkPairingOutcome.SourceAnswerNotValid,
    };
}
