// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// The pairing root does on this machine: exchange and apply in one step, then the link is attested as one of this server. With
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
    SignInSourceClient? signIn = null)
{
    /// <param name="codeText">The code of the house's pairing offer</param>
    public async Task<AppLinkPairingOutcome> PairAsync(string codeText, CancellationToken cancellationToken)
    {
        var common = options.Value;
        if (common.AppLink.ReturnOriginFor(common.Hosting) is null)
        {
            return AppLinkPairingOutcome.NoReturnOrigin;
        }

        var outcome = linked is null
            ? await ConnectAsync(codeText, cancellationToken)
            : OutcomeOf(await linked.ConnectAsync(codeText, replace: true, cancellationToken));
        if (outcome != AppLinkPairingOutcome.Paired)
        {
            return outcome;
        }

        await AttestAsync(cancellationToken);
        if (linked is not null && !await ApplyAsync(linked, cancellationToken))
        {
            await linked.DisconnectAsync(CancellationToken.None);
            return AppLinkPairingOutcome.NotApplied;
        }

        await MarkHouseOwnerAsync();
        await AskHouseAsync(cancellationToken);
        logger.LogInformation("Paired with the house by root");
        return AppLinkPairingOutcome.Paired;
    }

    /// <summary>
    /// After data was restored from a backup, before the app starts: what root attested about the link no longer holds, the app is
    /// paired again.
    /// </summary>
    public async Task ForgetSameServerAsync(CancellationToken cancellationToken)
    {
        using var lease = await gate.EnterAsync(cancellationToken);
        if (await store.OpenAsync(cancellationToken) is { } source)
        {
            source.SameServerLinkId = null;
            await store.SaveAsync(cancellationToken);
        }
    }

    // An app without copied settings: the link is all there is.
    private async Task<AppLinkPairingOutcome> ConnectAsync(string codeText, CancellationToken cancellationToken)
    {
        var common = options.Value;
        var code = AppLinkCode.Parse(codeText);
        if (code is null || (common.Hosting.IsServer
            && !code.Address.StartsWith(Uri.UriSchemeHttps + Uri.SchemeDelimiter, StringComparison.Ordinal)))
        {
            return AppLinkPairingOutcome.CodeNotValid;
        }

        using var lease = await gate.EnterAsync(cancellationToken);
        var appName = TextSanitizer.CleanName(common.AppLink.AppName, AppLinkLimits.NameLength);
        var (grant, problem) = await client.ExchangeAsync(code, appName, cancellationToken);
        if (grant is null)
        {
            return problem switch
            {
                AppLinkProblem.Refused => AppLinkPairingOutcome.CodeRefused,
                AppLinkProblem.Unreachable => AppLinkPairingOutcome.SourceUnreachable,
                _ => AppLinkPairingOutcome.SourceAnswerNotValid,
            };
        }

        var existing = await store.OpenAsync(cancellationToken);
        var source = existing ?? new AppLinkSource { Id = AppLinkSource.SingleId };
        AppLinkSourceRow.Fill(source, grant, code, protector, time.GetUtcNow().UtcDateTime);
        source.State = AppLinkLinkState.Active;
        if (existing is null)
        {
            store.Add(source);
        }

        await store.SaveAsync(cancellationToken);
        return AppLinkPairingOutcome.Paired;
    }

    private async Task AttestAsync(CancellationToken cancellationToken)
    {
        using var lease = await gate.EnterAsync(cancellationToken);
        if (await store.OpenAsync(cancellationToken) is { } source)
        {
            source.SameServerLinkId = source.LinkId;
            await store.SaveAsync(cancellationToken);
        }
    }

    private static async Task<bool> ApplyAsync(AppLinkLinkedService service, CancellationToken cancellationToken)
    {
        var preview = await service.PreviewAsync(cancellationToken);
        return preview.Preview is { } shown
            && await service.ApplyAsync(shown.ContentTag, cancellationToken) == AppLinkOutcome.Done;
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
        await owners.MarkSignInAtHouseAsync(now);
        await sessions.RevokeOthersAsync(null, now);
    }

    // Asked once, so that nothing changed at the house falls between the pairing and the first question.
    private async Task AskHouseAsync(CancellationToken cancellationToken)
    {
        if (keeper is null || links is null || signIn is null
            || await keeper.UsableAsync(await links.ReadAsync(cancellationToken), cancellationToken) is not { } active)
        {
            return;
        }

        var call = await signIn.StatusAsync(
            active,
            new SignInStatusRequest { AttemptId = Guid.NewGuid(), Kind = SignInKinds.Text(SignInKind.Open) },
            SignInKind.Open);
        await keeper.ApplyAsync(active.LinkId, null, call);
    }

    private static AppLinkPairingOutcome OutcomeOf(AppLinkOutcome outcome) => outcome switch
    {
        AppLinkOutcome.Done => AppLinkPairingOutcome.Paired,
        AppLinkOutcome.CodeNotValid => AppLinkPairingOutcome.CodeNotValid,
        AppLinkOutcome.CodeRefused => AppLinkPairingOutcome.CodeRefused,
        AppLinkOutcome.SourceUnreachable => AppLinkPairingOutcome.SourceUnreachable,
        _ => AppLinkPairingOutcome.SourceAnswerNotValid,
    };
}
