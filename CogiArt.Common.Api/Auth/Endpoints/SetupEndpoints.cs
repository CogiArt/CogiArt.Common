// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.LocalApps;
using System.Security.Cryptography;
using System.Text;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Setup;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>
/// The first setup: <c>POST api/session/setup/code</c> checks the one-time setup code alone (204, 403 wrong, 429 blocked, 404 when no
/// code is needed or the owner exists), <c>POST api/session/setup</c> creates the owner (password length first, then the setup code),
/// retires the code and signs the owner in (204). In the server mode (unless <c>Auth.AllowPasswordOnlyInServerMode</c>) the setup also
/// names the authenticator set-up started with <c>api/session/setup/authenticator</c> and its first code; it answers 200 with the
/// recovery codes, the only time they are shown. A second setup is 409 (404 in the server mode, which names nothing).
/// </summary>
public static class SetupEndpoints
{
    public static async Task<IResult> CheckCodeAsync(
        HttpRequest request, IOwnerAccountRepository owners, ISetupCodeGate gate, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await JsonRequestBody.ReadAsync<SetupCodeInput>(
            request, AuthEndpointTexts.MaxBodyBytes, json.Value.SerializerOptions, AuthEndpointTexts.BodyKey, AuthEndpointTexts.BodyNotValid,
            cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        if (!gate.IsRequired || await owners.FindAsync(cancellationToken) is not null)
        {
            return Results.NotFound();
        }

        return CodeRefusal(request.HttpContext, gate.Verify(input!.SetupCode)) ?? Results.NoContent();
    }

    public static async Task<IResult> SetUpAsync(
        HttpRequest request, IOwnerAccountRepository owners, ISetupCodeGate gate, IOwnerPasswordHasher hasher, OwnerSessionIssuer issuer,
        SignInEventRecorder recorder, IPendingTotpEnrolmentStore pending, OwnerSecondFactor secondFactor, TimeProvider time,
        LocalAppStateFile localState, IOptions<CogiArtCommonOptions> options, IOptions<JsonOptions> json,
        CancellationToken cancellationToken)
    {
        var (input, refusal) = await JsonRequestBody.ReadAsync<SetupInput>(
            request, AuthEndpointTexts.MaxBodyBytes, json.Value.SerializerOptions, AuthEndpointTexts.BodyKey, AuthEndpointTexts.BodyNotValid,
            cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        var common = options.Value;
        if (common.Auth.SignInAtHouse || await owners.FindAsync(cancellationToken) is not null)
        {
            return common.Hosting.IsServer ? Results.NotFound() : Results.Conflict();
        }

        if (input!.Password!.Length < OwnerPasswordRules.MinLength)
        {
            return JsonRequestBody.Refused(AuthEndpointTexts.PasswordKey, AuthEndpointTexts.PasswordNotValid);
        }

        if (gate.IsRequired && CodeRefusal(request.HttpContext, gate.Verify(input.SetupCode)) is { } codeRefusal)
        {
            return codeRefusal;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var owner = new OwnerAccount
        {
            Id = SingleOwnerId.OwnerId, PasswordHash = hasher.Hash(input.Password), CreatedUtc = now, PasswordChangedUtc = now,
        };
        NewRecoveryCodes? codes = null;
        if (common.Auth.NeedsAuthenticatorAtSetup(common.Hosting))
        {
            if (string.IsNullOrEmpty(input.EnrolmentId) || string.IsNullOrEmpty(input.Code))
            {
                return JsonRequestBody.Refused(AuthEndpointTexts.SecondFactorKey, AuthEndpointTexts.SecondFactorRequired);
            }

            if (ConfirmSetupAuthenticator(input, owner, pending, secondFactor, now) is { } authenticatorRefusal)
            {
                return authenticatorRefusal;
            }

            codes = secondFactor.NewRecoveryCodes(now);
        }

        if (!await owners.TryAddAsync(owner, codes?.Rows ?? []))
        {
            return common.Hosting.IsServer ? Results.NotFound() : Results.Conflict();
        }

        gate.Retire();
        await localState.RefreshAsync();
        var method = owner.HasTotp ? OwnerAuthMethod.PasswordTotp : OwnerAuthMethod.Password;
        if (await SignInEndpoints.OpenSessionAsync(
                request.HttpContext, issuer, recorder, owner.CredentialVersion, SignInEventKind.Setup, method, SignInDeviceReader.Read(request.HttpContext), null)
            is { } failed)
        {
            return failed;
        }

        return codes is null ? Results.NoContent() : Results.Json(new RecoveryCodesResponse(codes.Plain), json.Value.SerializerOptions);
    }

    private static IResult? ConfirmSetupAuthenticator(
        SetupInput input, OwnerAccount owner, IPendingTotpEnrolmentStore pending, OwnerSecondFactor secondFactor, DateTime now)
    {
        var enrolment = pending.ReserveAttempt(InMemoryPendingTotpEnrolmentStore.SetupKey, now);
        if (enrolment?.EnrolmentId is null
            || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(enrolment.EnrolmentId), Encoding.ASCII.GetBytes(input.EnrolmentId!)))
        {
            return Results.NotFound();
        }

        var step = OwnerSecondFactor.MatchPending(enrolment.Base32Secret, input.Code, now);
        if (step is null)
        {
            return Results.UnprocessableEntity();
        }

        if (!pending.TryRemove(InMemoryPendingTotpEnrolmentStore.SetupKey, enrolment))
        {
            return Results.NotFound();
        }

        owner.ProtectedTotpSecret = secondFactor.Protect(enrolment.Base32Secret);
        owner.TotpLastStep = step;
        owner.TotpEnrolledUtc = now;
        return null;
    }

    internal static IResult? CodeRefusal(HttpContext context, SetupCodeVerdict verdict) => verdict.Result switch
    {
        SetupCodeCheck.Accepted => null,
        SetupCodeCheck.Blocked => AuthResults.TooManyAttempts(context, verdict.RetryAfter ?? TimeSpan.FromMinutes(SetupCodeRules.BlockMinutes)),
        _ => Results.StatusCode(StatusCodes.Status403Forbidden),
    };
}