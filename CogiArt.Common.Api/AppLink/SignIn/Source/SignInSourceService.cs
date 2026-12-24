// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.AppLink.Wire;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>
/// The source side of the sign-in: says yes to a request for the owner's own session and answers the linked app's collection, status
/// and sign-off sealed under the link key. A missing right is answered sealed as ended, never by a status code.
/// </summary>
/// <param name="approvals">The yeses</param>
/// <param name="issuer">Stores a yes</param>
/// <param name="fresh">The owner's proof for a session of a linked app</param>
/// <param name="sessions">The source's sessions</param>
/// <param name="right">Which link may use the sign-in</param>
/// <param name="clients">The connected apps</param>
/// <param name="protector">Opens the link key</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives link ids, never a secret</param>
public sealed class SignInSourceService(
    ISignInApprovalRepository approvals,
    SignInApprovalIssuer issuer,
    SignInFreshProofService fresh,
    ISignInSourceSessions sessions,
    ISignInLinkRight right,
    IAppLinkClientRepository clients,
    AppLinkSecretProtector protector,
    TimeProvider time,
    ILogger<SignInSourceService> logger)
{
    private static readonly TimeSpan MinimumRemaining = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Says yes for the owner's session; for a proof it only says what to ask the owner. Which app gets the
    /// answer is decided by the link named in the request alone; the asking side
    /// can only be compared with it.
    /// </summary>
    public async Task<SignInApproveAnswer> ApproveAsync(HttpContext http, SignInApproveInput input, CancellationToken cancellationToken)
    {
        if (SignInRequest.Parse(input.Request) is not { } request)
        {
            return Refused();
        }

        var session = await sessions.CurrentAsync(http, cancellationToken);
        if (session is null)
        {
            return new SignInApproveAnswer { Status = SignInApproveStatuses.SignedOut };
        }

        if (SignInAskingSide.FormRefusal(input) is { } unclear)
        {
            return Refused(unclear);
        }

        if (request.Kind == SignInKind.Fresh)
        {
            return await fresh.AskAsync(request, input, cancellationToken);
        }

        var client = await clients.FindAsync(request.LinkId, cancellationToken);
        if (request.Kind != SignInKind.Open || client?.State != AppLinkClientState.Active)
        {
            return Refused();
        }

        if (SignInAskingSide.LinkRefusal(input, client.ReturnOrigin) is { } foreign)
        {
            return Refused(foreign);
        }

        if (!await right.IsGrantedAsync(request.LinkId, cancellationToken)
            || (session.Restricted && !await HoldsRestrictedAsync(session, cancellationToken)))
        {
            return Refused();
        }

        if (await issuer.GiveAsync(request, session) is not { } release)
        {
            return Refused();
        }

        logger.LogInformation("A sign-in was approved for link {LinkId}", request.LinkId);
        return new SignInApproveAnswer
        {
            Status = SignInApproveStatuses.Done, Release = release, ReturnAddress = SignInPages.ReturnAddress(client.ReturnOrigin!),
            Restricted = session.Restricted,
        };
    }

    /// <returns>The sealed answer; null when the link's key cannot be opened</returns>
    public async Task<AppLinkSealedResponse?> CollectAsync(
        Guid linkId, SignInKind kind, SignInCollectRequest request, byte[] requestNumber, CancellationToken cancellationToken)
    {
        var (client, linkKey) = await LinkAsync(linkId, cancellationToken);
        if (client is null || linkKey is null)
        {
            return null;
        }

        var result = client.State == AppLinkClientState.Revoked
            ? SignInResult.Revoked()
            : await YesAsync(linkId, kind, request, cancellationToken);
        var context = new SignInAnswerContext(linkId, kind, request.AttemptId, null, requestNumber);
        return SignInAnswers.Seal(SignInAnswerPurpose.Approval, linkKey, context, result);
    }

    /// <returns>The sealed answer; null when the link's key cannot be opened</returns>
    public async Task<AppLinkSealedResponse?> StatusAsync(
        Guid linkId, SignInKind kind, SignInStatusRequest request, byte[] requestNumber, CancellationToken cancellationToken)
    {
        var (client, linkKey) = await LinkAsync(linkId, cancellationToken);
        if (client is null || linkKey is null)
        {
            return null;
        }

        var since = await SinceSignOutAsync(cancellationToken);
        var result = client.State == AppLinkClientState.Revoked
            ? SignInResult.Revoked(since)
            : await LivesAsync(linkId, kind, request, since, cancellationToken);
        if (request.WantsCredentialVersion)
        {
            result = result.WithCredentialVersion(await sessions.CredentialVersionAsync(cancellationToken));
        }

        var context = new SignInAnswerContext(linkId, kind, request.AttemptId, request.SessionReference, requestNumber);
        return SignInAnswers.Seal(SignInAnswerPurpose.Status, linkKey, context, result);
    }

    /// <summary>Ends the one session behind a reference this link was given; also without the right.</summary>
    /// <returns>The sealed answer; null when the link's key cannot be opened</returns>
    public async Task<AppLinkSealedResponse?> SignOffAsync(
        Guid linkId, SignInKind kind, SignInSignOffRequest request, byte[] requestNumber, CancellationToken cancellationToken)
    {
        var (client, linkKey) = await LinkAsync(linkId, cancellationToken);
        if (client is null || linkKey is null)
        {
            return null;
        }

        var result = SignInResult.Revoked();
        if (client.State == AppLinkClientState.Active)
        {
            var approval = await ReferencedAsync(linkId, kind, request.AttemptId, request.SessionReference, cancellationToken);
            if (approval is { EndedUtc: null })
            {
                await sessions.EndAsync(approval.SessionId, CancellationToken.None);
                await approvals.EndAsync(approval.Id, Now());
                logger.LogInformation("Link {LinkId} signed off", linkId);
            }

            result = SignInResult.Ended();
        }

        var context = new SignInAnswerContext(linkId, kind, request.AttemptId, request.SessionReference, requestNumber);
        return SignInAnswers.Seal(SignInAnswerPurpose.SignOff, linkKey, context, result);
    }

    private static SignInApproveAnswer Refused(string reason = SignInApproveReasons.NotAllowed) => SignInApproveAnswer.Refused(reason);

    private async Task<SignInResult> YesAsync(
        Guid linkId, SignInKind kind, SignInCollectRequest request, CancellationToken cancellationToken)
    {
        var no = SignInResult.Ended();
        if (!(kind == SignInKind.Open || (kind == SignInKind.Fresh && fresh.IsOffered)) || !await right.IsGrantedAsync(linkId, cancellationToken))
        {
            return no;
        }

        var approval = await approvals.FindAsync(linkId, request.AttemptId, cancellationToken);
        var now = Now();
        if (approval is not { CollectedUtc: null, EndedUtc: null } || approval.Kind != kind
            || (approval.Restricted && !request.AcceptsRestricted)
            || !SignInLimits.IsWithin(approval.ApprovedUtc, now, SignInLimits.ApprovalLifetime)
            || !SignInCollectionCheck.Matches(
                SignInVerifier.Parse(request.Verifier), SignInReleaseValue.Parse(request.ReleaseValue), approval.VerifierHash,
                approval.ReleaseValueHash))
        {
            return no;
        }

        var session = await sessions.FindAsync(approval.SessionId, cancellationToken);
        if (session is null || !await StillAsApprovedAsync(approval, session, cancellationToken) || session.EndsUtc - now < MinimumRemaining)
        {
            return no;
        }

        var reference = SignInSessionReference.Create();
        // A proof is used by its collection: its reference never stands for a session of the source.
        return await approvals.CollectAsync(approval.Id, SignInSessionReference.Hash(reference), now, kind == SignInKind.Fresh ? now : null)
            ? SignInResult.Alive(reference, session.EndsUtc - now, restricted: approval.Restricted)
            : no;
    }

    private async Task<SignInResult> LivesAsync(
        Guid linkId, SignInKind kind, SignInStatusRequest request, TimeSpan? since, CancellationToken cancellationToken)
    {
        var ended = SignInResult.Ended(since);
        if (!await right.IsGrantedAsync(linkId, cancellationToken))
        {
            return ended;
        }

        if (kind == SignInKind.Fresh && request.SessionReference is null)
        {
            return request.VerifierHash is { } hash && fresh.Announce(linkId, request.AttemptId, hash)
                ? SignInResult.Alive(sinceSignOutEverywhere: since)
                : ended;
        }

        if (request.SessionReference is null)
        {
            return SignInResult.Alive(sinceSignOutEverywhere: since);
        }

        var approval = await ReferencedAsync(linkId, kind, request.AttemptId, request.SessionReference, cancellationToken);
        if (approval is not { EndedUtc: null })
        {
            return ended;
        }

        var session = await sessions.FindAsync(approval.SessionId, cancellationToken);
        var now = Now();
        if (session is null || !await StillAsApprovedAsync(approval, session, cancellationToken) || session.EndsUtc - now < MinimumRemaining)
        {
            await approvals.EndAsync(approval.Id, now);
            return ended;
        }

        if (request.Used)
        {
            await sessions.UsedAsync(approval.SessionId, CancellationToken.None);
        }

        return SignInResult.Alive(remaining: session.EndsUtc - now, sinceSignOutEverywhere: since);
    }

    private async Task<bool> StillAsApprovedAsync(SignInApproval approval, SignInSourceSession session, CancellationToken cancellationToken) =>
        session.Restricted == approval.Restricted
        && (!approval.Restricted || await HoldsRestrictedAsync(session, cancellationToken));

    // A restricted yes holds only until the owner signs in normally at the source, counted from the start of the restricted session:
    // counted from the yes, an old emergency session would just say yes again after that sign-in.
    private async Task<bool> HoldsRestrictedAsync(SignInSourceSession session, CancellationToken cancellationToken) =>
        session.StartedUtc is { } started && !await sessions.SignedInNormallySinceAsync(started, cancellationToken);

    private async Task<SignInApproval?> ReferencedAsync(
        Guid linkId, SignInKind kind, Guid attemptId, string reference, CancellationToken cancellationToken)
    {
        var approval = await approvals.FindByReferenceAsync(linkId, SignInSessionReference.Hash(reference), cancellationToken);
        return approval is not null && approval.AttemptId == attemptId && approval.Kind == kind ? approval : null;
    }

    private async Task<(AppLinkClient? Client, byte[]? LinkKey)> LinkAsync(Guid linkId, CancellationToken cancellationToken)
    {
        var client = await clients.FindAsync(linkId, cancellationToken);
        return client is null || client.State == AppLinkClientState.Waiting
            ? (null, null)
            : (client, protector.Unprotect(client.ProtectedLinkKey));
    }

    private async Task<TimeSpan?> SinceSignOutAsync(CancellationToken cancellationToken)
    {
        if (await sessions.LastSignedOutEverywhereAsync(cancellationToken) is not { } signedOut)
        {
            return null;
        }

        var now = Now();
        if (signedOut > now)
        {
            await sessions.MoveSignedOutEverywhereAsync(now, CancellationToken.None);
            return TimeSpan.Zero;
        }

        return now - signedOut;
    }

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
