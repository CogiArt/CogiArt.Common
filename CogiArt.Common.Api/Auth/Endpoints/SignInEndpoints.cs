// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>
/// Sign-in and sign-out. The sign-in reads and checks the body first (400, never counted, never hashed; an owner with an authenticator
/// must send its code or a recovery code, else 400), then counts the attempt on the brake of its way before the password hash is computed
/// (429 with <c>Retry-After</c> when locked; the count is written before any cancellable step): the password way (password alone, or with
/// the authenticator code) on <c>pw:global</c> and the address with the strike rule; the recovery-code way first on <c>rc:ip</c> and
/// then exactly like the password way (strike rule included, so a spray on it cannot lock the owner out sooner), then on
/// <c>rc:global</c> behind a right password (<c>rc:shadow</c> behind a wrong one). The password and the second factor are both always
/// checked, so a wrong and a right password do the same work; a code is used up only behind a right password. Every wrong secret answers
/// 401 alike. A right code is stored as used atomically (a code or a recovery
/// code works once), a recovery code together with the session it opens. Then a new session opens (the session of the cookie the request
/// came with is revoked), the counters of the way are
/// cleared, the address is remembered as known-good and the cookie is set. An owner with an authenticator never gets a session from the
/// password alone. The sign-out revokes the session of a valid cookie, deletes the cookie and is always 204.
/// </summary>
public static class SignInEndpoints
{
    public static async Task<IResult> SignInAsync(
        HttpRequest request, IOwnerAccountRepository owners, IOwnerPasswordHasher hasher, IAuthThrottleRepository throttle,
        OwnerSecondFactor secondFactor, IOwnerSecondFactorRepository factors, OwnerSessionIssuer issuer, SignInEventRecorder recorder,
        TimeProvider time, IOptions<CogiArtCommonOptions> options, IOptions<JsonOptions> json, ILoggerFactory loggers,
        CancellationToken cancellationToken)
    {
        var (input, refusal) = await JsonRequestBody.ReadAsync<LoginInput>(
            request, AuthEndpointTexts.MaxBodyBytes, json.Value.SerializerOptions, AuthEndpointTexts.BodyKey, AuthEndpointTexts.BodyNotValid,
            cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        var context = request.HttpContext;
        var common = options.Value;
        var owner = await owners.FindAsync(cancellationToken);
        // Before the hasher and the brake: with the sign-in at the house no password is even looked at.
        if (owner is null || common.Auth.SignsInAtHouse(owner))
        {
            return Results.Conflict();
        }

        var serverRule = common.Auth.NeedsAuthenticatorAtSetup(common.Hosting);
        var needsCode = owner.HasTotp || serverRule;
        var recoveryWay = needsCode && !string.IsNullOrEmpty(input!.RecoveryCode);
        if (needsCode && !recoveryWay && string.IsNullOrEmpty(input!.Code))
        {
            return JsonRequestBody.Refused(AuthEndpointTexts.SecondFactorKey, AuthEndpointTexts.SecondFactorRequired);
        }

        var replaced = (await OwnerCookieSession.ReadAsync(context))?.Id;
        var device = SignInDeviceReader.Read(context);
        var now = time.GetUtcNow().UtcDateTime;
        var counters = AuthThrottleCounters.ForPassword(device.Ip, common.Hosting.IsServer);
        IReadOnlyList<AuthThrottleCounter> recoveryAddress = recoveryWay ? [AuthThrottleCounters.ForRecoveryAddress(device.Ip)] : [];
        var addressReservation = await throttle.ReserveAsync(recoveryAddress, [], now);
        if (addressReservation.RetryAfter is { } addressWait)
        {
            return AuthResults.TooManyAttempts(context, addressWait);
        }

        var reservation = await throttle.ReservePasswordAsync(counters, now, common.Auth.StrikeBudgetPerLock);
        if (reservation.RetryAfter is { } wait)
        {
            return AuthResults.TooManyAttempts(context, wait);
        }

        reservation = reservation with { LockedScopes = [.. addressReservation.LockedScopes, .. reservation.LockedScopes] };

        var method = recoveryWay ? OwnerAuthMethod.PasswordRecoveryCode : needsCode ? OwnerAuthMethod.PasswordTotp : OwnerAuthMethod.Password;
        var check = hasher.Verify(owner.PasswordHash, input!.Password!);
        var wrongPassword = check == OwnerPasswordCheck.Wrong;
        var secondFactorPassed = false;
        Guid? recoveryCodeId = null;
        if (needsCode)
        {
            var (passed, codeId, wayScopes) = await SecondFactorPassedAsync(owner, input, recoveryWay, !wrongPassword, secondFactor, factors, throttle, now);
            reservation = reservation with { LockedScopes = [.. reservation.LockedScopes, .. wayScopes] };
            secondFactorPassed = passed;
            recoveryCodeId = codeId;
        }
        if (wrongPassword)
        {
            await recorder.RecordFailureAsync(SignInEventKind.SignIn, method, device, null, reservation);
            return Results.Unauthorized();
        }

        if (needsCode && !secondFactorPassed)
        {
            if (!owner.HasTotp && serverRule)
            {
                loggers.CreateLogger(typeof(SignInEndpoints)).LogWarning("Owner sign-in refused: {Problem}", KcAuthOptions.ServerOwnerWithoutAuthenticatorMessage);
            }

            await recorder.RecordFailureAsync(SignInEventKind.SecondFactorRefused, method, device, null, reservation);
            return Results.Unauthorized();
        }

        if (check == OwnerPasswordCheck.CorrectRehashNeeded)
        {
            await owners.SavePasswordHashAsync(owner.PasswordHash, hasher.Hash(input.Password!));
        }

        if (await OpenSessionAsync(context, issuer, recorder, owner.CredentialVersion, SignInEventKind.SignIn, method, device, replaced, recoveryWay, recoveryCodeId) is { } failed)
        {
            if (recoveryWay)
            {
                await recorder.RecordFailureAsync(SignInEventKind.SecondFactorRefused, method, device, null, reservation);
            }

            return failed;
        }

        await throttle.ClearAsync(recoveryWay ? [.. recoveryAddress, .. counters, AuthThrottleCounters.RecoveryPath, AuthThrottleCounters.RecoveryPathShadow] : counters);
        await throttle.RememberGoodAddressAsync(AuthThrottleCounters.AddressKey(device.Ip), now, TimeSpan.FromDays(common.Auth.KnownAddressDays));
        return Results.NoContent();
    }

    public static async Task<IResult> SignOutAsync(
        HttpContext context, IOwnerSessionRepository sessions, SignInEventRecorder recorder, TimeProvider time,
        IOptions<CogiArtCommonOptions> options, [FromServices] IEnumerable<IOwnerSessionGate> gates)
    {
        var current = await OwnerCookieSession.ReadAsync(context);
        foreach (var gate in gates)
        {
            await gate.SigningOutAsync(context, current, context.RequestAborted);
        }

        if (current is { } session
            && await sessions.RevokeAsync(session.Id, time.GetUtcNow().UtcDateTime))
        {
            await recorder.RecordAsync(SignInEventKind.SignOut, SignInEventOutcome.Succeeded, null, SignInDeviceReader.Read(context), session.Id);
        }

        await context.SignOutAsync(options.Value.Auth.SchemeName);
        return Results.NoContent();
    }

    /// <summary>Opens the session, sets the cookie and records the success.</summary>
    /// <returns>Null when the session was opened; 401 when the credential version changed or the recovery code was used
    /// meanwhile, or a restricted session found no place</returns>
    internal static async Task<IResult?> OpenSessionAsync(
        HttpContext context, OwnerSessionIssuer issuer, SignInEventRecorder recorder, long verifiedCredentialVersion, SignInEventKind kind,
        OwnerAuthMethod method, SignInDevice device, Guid? replaced, bool recoveryRestricted = false, Guid? recoveryCodeId = null)
    {
        var opened = await issuer.OpenAsync(verifiedCredentialVersion, method, device, replaced, recoveryRestricted, recoveryCodeId);
        if (opened is null)
        {
            return Results.Unauthorized();
        }

        await context.SignInOwnerAsync(opened.PlainToken);
        await recorder.RecordAsync(kind, SignInEventOutcome.Succeeded, method, device, opened.Id);
        return null;
    }

    /// <summary>
    /// Fail closed, and the same work behind a wrong and a right password: the authenticator code is matched (its step stored as used only
    /// behind a right password, so it works once and a wrong password never uses it up), or every unused recovery code is checked against
    /// the typed one and the recovery way counted (on <c>rc:global</c> behind a right password, on <c>rc:shadow</c> behind a wrong one;
    /// while <c>rc:global</c> is locked every attempt fails alike). A recovery code is only matched
    /// here: it is used up together with the session it opens.
    /// </summary>
    /// <returns>Whether the second factor passed, the recovery code it passed with, and the scopes a count locked</returns>
    private static async Task<(bool Passed, Guid? RecoveryCodeId, IReadOnlyList<AuthThrottleScope> LockedScopes)> SecondFactorPassedAsync(
        OwnerAccount owner, LoginInput input, bool recoveryWay, bool passwordRight, OwnerSecondFactor secondFactor,
        IOwnerSecondFactorRepository factors, IAuthThrottleRepository throttle, DateTime now)
    {
        if (recoveryWay)
        {
            var stored = await secondFactor.MatchRecoveryCodeAsync(input.RecoveryCode, CancellationToken.None);
            IReadOnlyList<AuthThrottleCounter> path = [AuthThrottleCounters.RecoveryPath];
            IReadOnlyList<AuthThrottleCounter> shadow = [AuthThrottleCounters.RecoveryPathShadow];
            var wayReservation = await throttle.ReserveAsync(passwordRight ? path : shadow, passwordRight ? shadow : path, now);
            var passed = passwordRight && wayReservation.RetryAfter is null ? stored?.Id : null;
            return (passed is not null, passed, wayReservation.LockedScopes);
        }

        var step = secondFactor.MatchTotp(owner, input.Code, now);
        var accepted = passwordRight && owner.HasTotp && step is not null && await factors.TryAcceptTotpStepAsync(step.Value);
        return (accepted, null, []);
    }
}