// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>
/// The owner's proof at the source for one session of a linked app. The app's server announces its request first, so an invented one is
/// never shown. The route asks <see cref="RefusalAsync"/>, then for password and code, and only then calls <see cref="ApproveAsync"/>:
/// a request that is refused anyway uses up no code.
/// </summary>
/// <param name="announcements">The announced requests</param>
/// <param name="pause">The refusals of the owner</param>
/// <param name="issuer">Stores the yes</param>
/// <param name="sessions">The source's sessions</param>
/// <param name="right">Which link may use the sign-in</param>
/// <param name="clients">The connected apps</param>
/// <param name="options">Whether the source offers the proof</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives link ids, never a secret</param>
public sealed class SignInFreshProofService(
    SignInAnnouncementStore announcements,
    SignInRefusalPause pause,
    SignInApprovalIssuer issuer,
    ISignInSourceSessions sessions,
    ISignInLinkRight right,
    IAppLinkClientRepository clients,
    IOptions<CogiArtCommonOptions> options,
    TimeProvider time,
    ILogger<SignInFreshProofService> logger)
{
    /// <summary>The source offers the proof (AppLink.FreshProofEnabled).</summary>
    public bool IsOffered => options.Value.AppLink.FreshProofEnabled;

    /// <summary>Remembers a request the linked app's server announced over its own link.</summary>
    /// <returns>False when the source offers no proof</returns>
    public bool Announce(Guid linkId, Guid attemptId, string verifierHash)
    {
        if (!IsOffered)
        {
            return false;
        }

        announcements.Add(linkId, attemptId, verifierHash, Now());
        return true;
    }

    /// <summary>What the source's page shows for a request: the question with the app's name, or why there is none.</summary>
    /// <param name="request">The request</param>
    /// <param name="input">It with its asking side, which passed <see cref="SignInAskingSide.FormRefusal"/></param>
    /// <param name="cancellationToken">Cancels the work</param>
    public async Task<SignInApproveAnswer> AskAsync(SignInRequest request, SignInApproveInput input, CancellationToken cancellationToken)
    {
        var (client, refusal) = await FindAsync(request, input, cancellationToken);
        return refusal ?? await BlockedAsync(request, cancellationToken)
            ?? new SignInApproveAnswer { Status = SignInApproveStatuses.Ask, AppName = client!.PairingAppName ?? client.Label };
    }

    /// <returns>Why this request gets no yes whatever the proof; null when password and code decide</returns>
    public async Task<SignInApproveAnswer?> RefusalAsync(HttpContext http, SignInApproveInput input, CancellationToken cancellationToken) =>
        (await CheckAsync(http, input, cancellationToken)).Refusal;

    /// <summary>Uses the announcement up and gives the yes. Only called after the owner's proof was accepted for this very request.</summary>
    public async Task<SignInApproveAnswer> ApproveAsync(HttpContext http, SignInApproveInput input, CancellationToken cancellationToken)
    {
        // Asked again: while the proof was checked the right, the link or the pause may have changed.
        var (request, client, session, refusal) = await CheckAsync(http, input, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        if (!announcements.TryTake(request!, Now()) || await issuer.GiveAsync(request!, session!) is not { } release)
        {
            return SignInApproveAnswer.Refused();
        }

        logger.LogInformation("A proof was given for link {LinkId}", client!.Id);
        return new SignInApproveAnswer
        {
            Status = SignInApproveStatuses.Done, Release = release, ReturnAddress = SignInPages.ReturnAddress(client.ReturnOrigin!),
        };
    }

    /// <summary>
    /// The owner did not ask for this. Any session of the owner may say so, also an emergency one, and also in a pause; only an announced
    /// request counts, and it counts once.
    /// </summary>
    public async Task<SignInRefuseAnswer> RefuseAsync(HttpContext http, SignInApproveInput input, CancellationToken cancellationToken)
    {
        if (SignInRequest.Parse(input.Request) is not { } request || SignInAskingSide.FormRefusal(input) is not null
            || await sessions.CurrentAsync(http, cancellationToken) is null)
        {
            return new SignInRefuseAnswer(null);
        }

        var (client, refusal) = await FindAsync(request, input, cancellationToken);
        if (refusal is not null || !announcements.TryTake(request, Now()))
        {
            return new SignInRefuseAnswer(null);
        }

        pause.Count(request.LinkId, Now());
        logger.LogInformation("The owner refused a proof for link {LinkId}", request.LinkId);
        return new SignInRefuseAnswer(SignInPages.ReturnAddress(client!.ReturnOrigin!));
    }

    private async Task<(SignInRequest? Request, AppLinkClient? Client, SignInSourceSession? Session, SignInApproveAnswer? Refusal)> CheckAsync(
        HttpContext http, SignInApproveInput input, CancellationToken cancellationToken)
    {
        if (SignInRequest.Parse(input.Request) is not { } request)
        {
            return (null, null, null, SignInApproveAnswer.Refused());
        }

        if (SignInAskingSide.FormRefusal(input) is { } unclear)
        {
            return (request, null, null, SignInApproveAnswer.Refused(unclear));
        }

        var (client, refusal) = await FindAsync(request, input, cancellationToken);
        refusal ??= await BlockedAsync(request, cancellationToken);
        if (refusal is not null)
        {
            return (request, client, null, refusal);
        }

        var session = await sessions.CurrentAsync(http, cancellationToken);
        return session switch
        {
            null => (request, client, null, new SignInApproveAnswer { Status = SignInApproveStatuses.SignedOut }),
            { Restricted: true } => (request, client, session, SignInApproveAnswer.Refused()),
            _ => (request, client, session, null),
        };
    }

    private async Task<(AppLinkClient? Client, SignInApproveAnswer? Refusal)> FindAsync(
        SignInRequest request, SignInApproveInput input, CancellationToken cancellationToken)
    {
        if (!IsOffered || request.Kind != SignInKind.Fresh
            || await clients.FindAsync(request.LinkId, cancellationToken) is not { State: AppLinkClientState.Active } client)
        {
            return (null, SignInApproveAnswer.Refused());
        }

        if (SignInAskingSide.LinkRefusal(input, client.ReturnOrigin) is { } foreign)
        {
            return (client, SignInApproveAnswer.Refused(foreign));
        }

        return (client, announcements.Contains(request, Now()) ? null : SignInApproveAnswer.Refused());
    }

    private async Task<SignInApproveAnswer?> BlockedAsync(SignInRequest request, CancellationToken cancellationToken)
    {
        if (pause.IsPaused(request.LinkId, Now()))
        {
            return new SignInApproveAnswer { Status = SignInApproveStatuses.Paused };
        }

        return await right.IsGrantedAsync(request.LinkId, cancellationToken) ? null : SignInApproveAnswer.Refused();
    }

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
