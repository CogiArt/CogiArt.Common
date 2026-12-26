// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Web;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Auth.OwnProof;

/// <summary>
/// The check behind a proven route, run after every other filter of the route: flood limit, then password and authenticator code of
/// the request's own header through <see cref="StepUpCodeCheck"/> (brake, one use of a code, sign-in log). It neither renews the
/// sign-in time nor stores anything. A route marked with <see cref="KcPasskeyProof.AllowPasskeyProof"/> takes a passkey in place of both
/// (<see cref="PasskeyProofCheck"/>), except in a restricted session. Every answer of such a request is <c>Cache-Control: no-store</c>.
/// </summary>
/// <param name="owners">The owner</param>
/// <param name="hasher">Checks the password</param>
/// <param name="check">Brake and code</param>
/// <param name="passkeys">Checks a passkey</param>
/// <param name="events">The sign-in log</param>
/// <param name="flood">The flood limit</param>
/// <param name="time">The clock</param>
/// <param name="logger">Names the route of a proven and of a refused action</param>
public sealed class OwnProofGate(
    IOwnerAccountRepository owners, IOwnerPasswordHasher hasher, StepUpCodeCheck check, PasskeyProofCheck passkeys, SignInEventRecorder events,
    OwnProofFloodGate flood, TimeProvider time, ILogger<OwnProofGate> logger)
{
    /// <summary>The request item with the credential version the proof was checked against.</summary>
    internal static readonly object VerifiedCredentialVersion = new();

    /// <returns>The number the proof of this request was checked against; without a proof that of the owner row the handler read</returns>
    internal static long CredentialVersionOf(HttpContext http, OwnerAccount owner) =>
        http.Items[VerifiedCredentialVersion] as long? ?? owner.CredentialVersion;

    private const string AcceptedMessage = "Own proof accepted: {Route}";
    private const string RefusedMessage = "Own proof refused: {Route}";

    /// <returns>Null when the request carries a right proof, otherwise the answer</returns>
    public async Task<IResult?> RefusalAsync(HttpContext http)
    {
        http.Response.Headers.CacheControl = Endpoints.AuthEndpointTexts.NoStore;
        if (OwnerSessionFeature.Of(http) is not { } session)
        {
            return Results.StatusCode(StatusCodes.Status401Unauthorized);
        }

        if (!flood.Gate.TryPass(http))
        {
            return Results.StatusCode(StatusCodes.Status429TooManyRequests);
        }

        var owner = await owners.FindAsync(http.RequestAborted);
        if (owner is null)
        {
            return Results.StatusCode(StatusCodes.Status401Unauthorized);
        }

        var passwordAloneAllowed = http.GetEndpoint()?.Metadata.GetMetadata<KcOwnProofPasswordAloneMetadata>() is not null;
        if (!owner.HasTotp && !passwordAloneAllowed)
        {
            return Marked(http, Results.Problem(
                statusCode: StatusCodes.Status409Conflict, title: OwnProofTexts.AuthenticatorRequiredTitle));
        }

        var (present, proof) = OwnProofHeader.Read(http.Request);
        if (!present)
        {
            if (await passkeys.IsOfferedAsync(http))
            {
                http.Response.Headers[OwnProofTexts.PasskeyHeaderName] = OwnProofTexts.PasskeyOffered;
            }

            return Marked(http, Results.StatusCode(StatusCodes.Status403Forbidden));
        }

        var device = SignInDeviceReader.Read(http);
        if (proof?.Passkey is not null)
        {
            return await PasskeyRefusalAsync(http, owner, session, device, proof);
        }

        var attempt = new StepUpCodeAttempt(
            session.Id, device, SignInEventKind.ActionConfirmed, proof?.Code, owner.HasTotp,
            () => proof?.Password is { } password && hasher.Verify(owner.PasswordHash, password) != OwnerPasswordCheck.Wrong,
            session.AuthMethod == OwnerAuthMethod.Linked);
        if (await check.CheckAsync(owner, attempt, time.GetUtcNow().UtcDateTime) is { } failed)
        {
            logger.LogInformation(RefusedMessage, OwnProofRouteKey.Of(http));
            return Marked(http, failed.Result == SecondFactorResult.Locked
                ? AuthResults.TooManyAttempts(http, failed.RetryAfter ?? TimeSpan.Zero)
                : failed.Result == SecondFactorResult.CodeUsed
                    ? Results.Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: OwnProofTexts.CodeUsedTitle)
                    : Results.UnprocessableEntity());
        }

        await AcceptAsync(http, owner, session, device, StepUpCodeCheck.MethodOf(attempt));
        return null;
    }

    private async Task<IResult?> PasskeyRefusalAsync(
        HttpContext http, OwnerAccount owner, ValidatedOwnerSession session, SignInDevice device, OwnProofPayload proof)
    {
        if (!await passkeys.IsTakenAsync(http))
        {
            logger.LogInformation(RefusedMessage, OwnProofRouteKey.Of(http));
            return Marked(http, Results.Problem(
                statusCode: StatusCodes.Status403Forbidden, title: OwnProofTexts.PasswordAndCodeRequiredTitle));
        }

        var failed = proof is { Password: null, Code: null }
            ? await passkeys.CheckAsync(http, owner, session.Id, device, proof.Passkey!)
            : new SecondFactorOutcome(SecondFactorResult.Refused);
        if (failed is not null)
        {
            logger.LogInformation(RefusedMessage, OwnProofRouteKey.Of(http));
            return Marked(http, failed.Result == SecondFactorResult.Locked
                ? AuthResults.TooManyAttempts(http, failed.RetryAfter ?? TimeSpan.Zero)
                : Results.Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: OwnProofTexts.PasskeyRefusedTitle));
        }

        await AcceptAsync(http, owner, session, device, OwnerAuthMethod.Passkey);
        return null;
    }

    private async Task AcceptAsync(
        HttpContext http, OwnerAccount owner, ValidatedOwnerSession session, SignInDevice device, OwnerAuthMethod method)
    {
        await events.RecordAsync(SignInEventKind.ActionConfirmed, SignInEventOutcome.Succeeded, method, device, session.Id);
        logger.LogInformation(AcceptedMessage, OwnProofRouteKey.Of(http));
        http.Items[VerifiedCredentialVersion] = owner.CredentialVersion;
    }

    private static IResult Marked(HttpContext http, IResult answer)
    {
        http.Response.Headers[KcFreshSignIn.HeaderName] = OwnProofTexts.HeaderValue;
        return answer;
    }
}
