// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.OwnProof;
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
/// The second-factor routes. Owner routes (Auth cookie): the state; the step-up (password and, with an authenticator, its code; renews only
/// the freshness of the session); the set-up of the authenticator (start, with a current code when one is in use, except in a session opened
/// with a recovery code; confirm with a code, which stores the secret encrypted, makes new recovery codes and ends every other session);
/// its removal (local mode only, with a code); new recovery codes (with a current code). The first setup of the server mode starts its
/// authenticator set-up with the setup code (<c>api/session/setup/authenticator</c>). Answers: 400 code missing, 422 wrong, 429 locked,
/// 404 no set-up waits, 409 not possible now.
/// </summary>
public static class SecondFactorEndpoints
{
    private const string SessionKeyFormat = "N";

    public static async Task<IResult> StatusAsync(
        HttpContext context, IOwnerAccountRepository owners, IOwnerSecondFactorRepository factors, IOptions<CogiArtCommonOptions> options,
        IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var owner = await owners.FindAsync(cancellationToken);
        if (owner is null || OwnerSessionFeature.Of(context) is not { } session)
        {
            return Results.Unauthorized();
        }

        var left = owner.HasTotp ? (await factors.ListUnusedRecoveryCodesAsync(cancellationToken)).Count : 0;
        return Results.Json(
            new SecondFactorStatusResponse(
                owner.HasTotp, owner.TotpEnrolledUtc, left, owner.HasTotp && !options.Value.Hosting.IsServer,
                NeedsCurrentCode(owner, session) && !options.Value.Auth.OwnProofPerAction, options.Value.Auth.OwnProofPerAction),
            json.Value.SerializerOptions);
    }

    public static async Task<IResult> StepUpAsync(
        HttpRequest request, IOwnerAccountRepository owners, IOwnerPasswordHasher hasher, StepUpCodeCheck check, IOwnerSessionRepository sessions,
        SignInEventRecorder events, TimeProvider time, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal, owner, session) = await ReadAsync<StepUpInput>(request, owners, json, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        if (owner!.HasTotp && string.IsNullOrEmpty(input!.Code))
        {
            return Outcome(request.HttpContext, new SecondFactorOutcome(SecondFactorResult.CodeMissing));
        }

        var device = SignInDeviceReader.Read(request.HttpContext);
        var attempt = new StepUpCodeAttempt(
            session!.Id, device, SignInEventKind.StepUp, input!.Code, owner.HasTotp,
            () => hasher.Verify(owner.PasswordHash, input.Password!) != OwnerPasswordCheck.Wrong,
            session.AuthMethod == OwnerAuthMethod.Linked);
        var now = time.GetUtcNow().UtcDateTime;
        if (await check.CheckAsync(owner, attempt, now) is { } failed)
        {
            return Outcome(request.HttpContext, failed);
        }

        if (!await sessions.RenewAuthenticationAsync(session.Id, now))
        {
            return Results.Unauthorized();
        }

        await events.RecordAsync(SignInEventKind.StepUp, SignInEventOutcome.Succeeded, StepUpCodeCheck.MethodOf(attempt), device, session.Id);
        return Results.NoContent();
    }

    public static async Task<IResult> StartEnrolmentAsync(
        HttpRequest request, IOwnerAccountRepository owners, StepUpCodeCheck check, IPendingTotpEnrolmentStore pending,
        OwnerSecondFactor secondFactor, TimeProvider time, IOptions<CogiArtCommonOptions> options, IOptions<JsonOptions> json,
        CancellationToken cancellationToken)
    {
        var (input, refusal, owner, session) = await ReadAsync<CurrentCodeInput>(request, owners, json, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (!options.Value.Auth.OwnProofPerAction && NeedsCurrentCode(owner!, session!)
            && await CheckCurrentCodeAsync(request, check, owner!, session!, SignInEventKind.TotpEnabled, input!.CurrentCode, now) is { } failed)
        {
            return failed;
        }

        var enrolment = OwnerSecondFactor.NewEnrolment(now.AddMinutes(TotpDefaults.PendingEnrolmentMinutes), false);
        pending.Put(SessionKey(session!), enrolment);
        return EnrolmentResult(secondFactor, enrolment, options.Value.Auth.OwnProofPerAction, json);
    }

    public static async Task<IResult> ConfirmEnrolmentAsync(
        HttpRequest request, IOwnerAccountRepository owners, IPendingTotpEnrolmentStore pending, OwnerSecondFactor secondFactor,
        IOwnerSecondFactorRepository factors, SignInEventRecorder events, TimeProvider time, IOptions<JsonOptions> json,
        CancellationToken cancellationToken)
    {
        var (input, refusal, owner, session) = await ReadAsync<CodeInput>(request, owners, json, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var key = SessionKey(session!);
        var enrolment = pending.ReserveAttempt(key, now);
        if (enrolment is null)
        {
            return Outcome(request.HttpContext, new SecondFactorOutcome(SecondFactorResult.NoPendingEnrolment));
        }

        var step = OwnerSecondFactor.MatchPending(enrolment.Base32Secret, input!.Code, now);
        if (step is null)
        {
            return Outcome(request.HttpContext, new SecondFactorOutcome(SecondFactorResult.Refused));
        }

        if (!pending.TryRemove(key, enrolment))
        {
            return Outcome(request.HttpContext, new SecondFactorOutcome(SecondFactorResult.NoPendingEnrolment));
        }

        var codes = secondFactor.NewRecoveryCodes(now);
        if (!await factors.EnableTotpAsync(
                owner!.CredentialVersion, secondFactor.Protect(enrolment.Base32Secret), step.Value, now, codes.Rows, session!.Id))
        {
            return await AuthResults.SessionChangedAsync(request.HttpContext, session.Id, cancellationToken);
        }

        await events.RecordAsync(
            SignInEventKind.TotpEnabled, SignInEventOutcome.Succeeded, OwnerAuthMethod.PasswordTotp, SignInDeviceReader.Read(request.HttpContext), session.Id);
        return Results.Json(new RecoveryCodesResponse(codes.Plain), json.Value.SerializerOptions);
    }

    public static async Task<IResult> DisableAsync(
        HttpRequest request, IOwnerAccountRepository owners, StepUpCodeCheck check, IOwnerSecondFactorRepository factors,
        SignInEventRecorder events, TimeProvider time, IOptions<CogiArtCommonOptions> options, IOptions<JsonOptions> json,
        CancellationToken cancellationToken)
    {
        var (input, refusal, owner, session) = await ReadAsync<CodeInput>(request, owners, json, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        if (!owner!.HasTotp || options.Value.Hosting.IsServer)
        {
            return Outcome(request.HttpContext, new SecondFactorOutcome(SecondFactorResult.NotPossible));
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (!options.Value.Auth.OwnProofPerAction
            && await CheckCurrentCodeAsync(request, check, owner, session!, SignInEventKind.TotpDisabled, input!.Code, now) is { } failed)
        {
            return failed;
        }

        if (!await factors.DisableTotpAsync(OwnProofGate.CredentialVersionOf(request.HttpContext, owner), now, session!.Id))
        {
            return Outcome(request.HttpContext, new SecondFactorOutcome(SecondFactorResult.NotPossible));
        }

        await events.RecordAsync(
            SignInEventKind.TotpDisabled, SignInEventOutcome.Succeeded, OwnerAuthMethod.PasswordTotp, SignInDeviceReader.Read(request.HttpContext), session.Id);
        return Results.NoContent();
    }

    public static async Task<IResult> RenewRecoveryCodesAsync(
        HttpRequest request, IOwnerAccountRepository owners, StepUpCodeCheck check, OwnerSecondFactor secondFactor,
        IOwnerSecondFactorRepository factors, SignInEventRecorder events, TimeProvider time, IOptions<CogiArtCommonOptions> options,
        IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal, owner, session) = await ReadAsync<CurrentCodeInput>(request, owners, json, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        if (!owner!.HasTotp)
        {
            return Outcome(request.HttpContext, new SecondFactorOutcome(SecondFactorResult.NotPossible));
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (!options.Value.Auth.OwnProofPerAction && NeedsCurrentCode(owner, session!)
            && await CheckCurrentCodeAsync(request, check, owner, session!, SignInEventKind.RecoveryCodesRenewed, input!.CurrentCode, now) is { } failed)
        {
            return failed;
        }

        var codes = secondFactor.NewRecoveryCodes(now);
        if (!await factors.ReplaceRecoveryCodesAsync(OwnProofGate.CredentialVersionOf(request.HttpContext, owner), codes.Rows, now, session!.Id))
        {
            return Outcome(request.HttpContext, new SecondFactorOutcome(SecondFactorResult.NotPossible));
        }

        await events.RecordAsync(SignInEventKind.RecoveryCodesRenewed, SignInEventOutcome.Succeeded, null, SignInDeviceReader.Read(request.HttpContext), session.Id);
        return Results.Json(new RecoveryCodesResponse(codes.Plain), json.Value.SerializerOptions);
    }

    public static async Task<IResult> StartSetupEnrolmentAsync(
        HttpRequest request, IOwnerAccountRepository owners, ISetupCodeGate gate, IPendingTotpEnrolmentStore pending, OwnerSecondFactor secondFactor,
        TimeProvider time, IOptions<CogiArtCommonOptions> options, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await JsonRequestBody.ReadAsync<SetupCodeInput>(
            request, AuthEndpointTexts.MaxBodyBytes, json.Value.SerializerOptions, AuthEndpointTexts.BodyKey, AuthEndpointTexts.BodyNotValid,
            cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        var common = options.Value;
        if (common.Auth.SignInAtHouse || !common.Auth.NeedsAuthenticatorAtSetup(common.Hosting)
            || await owners.FindAsync(cancellationToken) is not null)
        {
            return Results.NotFound();
        }

        if (gate.IsRequired && SetupEndpoints.CodeRefusal(request.HttpContext, gate.Verify(input!.SetupCode)) is { } codeRefusal)
        {
            return codeRefusal;
        }

        var enrolment = OwnerSecondFactor.NewEnrolment(time.GetUtcNow().UtcDateTime.AddMinutes(TotpDefaults.PendingEnrolmentMinutes), true);
        pending.Put(InMemoryPendingTotpEnrolmentStore.SetupKey, enrolment);
        return EnrolmentResult(secondFactor, enrolment, common.Auth.OwnProofPerAction, json);
    }

    internal static IResult Outcome(HttpContext context, SecondFactorOutcome outcome) => outcome.Result switch
    {
        SecondFactorResult.Locked => AuthResults.TooManyAttempts(context, outcome.RetryAfter ?? TimeSpan.Zero),
        SecondFactorResult.CodeMissing => JsonRequestBody.Refused(AuthEndpointTexts.SecondFactorKey, AuthEndpointTexts.SecondFactorRequired),
        SecondFactorResult.NotPossible => Results.Conflict(),
        SecondFactorResult.NoPendingEnrolment => Results.NotFound(),
        _ => Results.UnprocessableEntity(),
    };

    private static bool NeedsCurrentCode(OwnerAccount owner, ValidatedOwnerSession session) =>
        owner.HasTotp && session.AuthMethod != OwnerAuthMethod.PasswordRecoveryCode;

    private static async Task<IResult?> CheckCurrentCodeAsync(
        HttpRequest request, StepUpCodeCheck check, OwnerAccount owner, ValidatedOwnerSession session, SignInEventKind kind, string? code, DateTime now)
    {
        if (string.IsNullOrEmpty(code))
        {
            return Outcome(request.HttpContext, new SecondFactorOutcome(SecondFactorResult.CodeMissing));
        }

        var attempt = new StepUpCodeAttempt(
            session.Id, SignInDeviceReader.Read(request.HttpContext), kind, code, Derived: session.AuthMethod == OwnerAuthMethod.Linked);
        return await check.CheckAsync(owner, attempt, now) is { } failed ? Outcome(request.HttpContext, failed) : null;
    }

    private static async Task<(TInput? Input, IResult? Refusal, OwnerAccount? Owner, ValidatedOwnerSession? Session)> ReadAsync<TInput>(
        HttpRequest request, IOwnerAccountRepository owners, IOptions<JsonOptions> json, CancellationToken cancellationToken)
        where TInput : class
    {
        if (OwnerSessionFeature.Of(request.HttpContext) is not { } session)
        {
            return (null, Results.Unauthorized(), null, null);
        }

        var (input, refusal) = await JsonRequestBody.ReadAsync<TInput>(
            request, AuthEndpointTexts.MaxBodyBytes, json.Value.SerializerOptions, AuthEndpointTexts.BodyKey, AuthEndpointTexts.BodyNotValid,
            cancellationToken);
        if (refusal is not null)
        {
            return (null, refusal, null, null);
        }

        var owner = await owners.FindAsync(cancellationToken);
        return owner is null ? (null, Results.Unauthorized(), null, null) : (input, null, owner, session);
    }

    private static IResult EnrolmentResult(
        OwnerSecondFactor secondFactor, PendingTotpEnrolment enrolment, bool ownProof, IOptions<JsonOptions> json) =>
        Results.Json(
            new TotpEnrolmentResponse(enrolment.Base32Secret, secondFactor.OtpAuthUri(enrolment.Base32Secret), enrolment.ExpiresUtc, enrolment.EnrolmentId,
                ownProof),
            json.Value.SerializerOptions);

    private static string SessionKey(ValidatedOwnerSession session) => session.Id.ToString(SessionKeyFormat, CultureInfo.InvariantCulture);
}