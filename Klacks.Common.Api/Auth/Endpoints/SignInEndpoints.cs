// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Auth.Accounts;
using Klacks.Common.Api.Auth.SecondFactor;
using Klacks.Common.Api.Auth.Sessions;
using Klacks.Common.Api.Auth.SignInLog;
using Klacks.Common.Api.Auth.Throttle;
using Klacks.Common.Api.Auth.Web;
using Klacks.Common.Api.Core;
using Klacks.Common.Api.Core.Http;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Klacks.Common.Api.Auth.Endpoints;

/// <summary>
/// Sign-in and sign-out. The sign-in reads and checks the body first (400, never counted, never hashed; an owner with an authenticator
/// must send its code or a recovery code, else 400), then counts the attempt on the brake of its way before the password hash is computed
/// (429 with <c>Retry-After</c> when locked; the count is written before any cancellable step): the password way (password alone, or with
/// the authenticator code) on <c>pw:global</c> and the address with the strike rule; the recovery-code way on <c>pw:global</c> and
/// <c>rc:ip</c>, refused while <c>rc:global</c> is locked, then on <c>rc:global</c> behind a right password (<c>rc:shadow</c> behind a
/// wrong one, so both do the same work). The password is checked first; only a right password lets the code be checked, so a wrong
/// password never uses up a code. Every wrong secret answers 401 alike. A right code is stored as used atomically (a code or a recovery
/// code works once). Then a new session opens (the session of the cookie the request came with is revoked), the counters of the way are
/// cleared, the address is remembered as known-good and the cookie is set. An owner with an authenticator never gets a session from the
/// password alone. The sign-out revokes the session of a valid cookie, deletes the cookie and is always 204.
/// </summary>
public static class SignInEndpoints
{
    public static async Task<IResult> SignInAsync(
        HttpRequest request, IOwnerAccountRepository owners, IOwnerPasswordHasher hasher, IAuthThrottleRepository throttle,
        OwnerSecondFactor secondFactor, IOwnerSecondFactorRepository factors, OwnerSessionIssuer issuer, SignInEventRecorder recorder,
        TimeProvider time, IOptions<KlacksCommonOptions> options, IOptions<JsonOptions> json, CancellationToken cancellationToken)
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
        if (owner is null)
        {
            return Results.Conflict();
        }

        var recoveryWay = !string.IsNullOrEmpty(input!.RecoveryCode);
        if (owner.HasTotp && !recoveryWay && string.IsNullOrEmpty(input.Code))
        {
            return JsonRequestBody.Refused(AuthEndpointTexts.SecondFactorKey, AuthEndpointTexts.SecondFactorRequired);
        }

        var replaced = (await OwnerCookieSession.ReadAsync(context))?.Id;
        var device = SignInDeviceReader.Read(context);
        var now = time.GetUtcNow().UtcDateTime;
        var counters = recoveryWay
            ? [.. AuthThrottleCounters.ForPasswordPath(common.Hosting.IsServer), AuthThrottleCounters.ForRecoveryAddress(device.Ip)]
            : AuthThrottleCounters.ForPassword(device.Ip, common.Hosting.IsServer);
        var reservation = recoveryWay
            ? await throttle.ReserveAsync(counters, [AuthThrottleCounters.RecoveryPath], now)
            : await throttle.ReservePasswordAsync(counters, now, common.Auth.StrikeBudgetPerLock);
        if (reservation.RetryAfter is { } wait)
        {
            return AuthResults.TooManyAttempts(context, wait);
        }

        var check = hasher.Verify(owner.PasswordHash, input.Password!);
        var method = recoveryWay ? OwnerAuthMethod.PasswordRecoveryCode : owner.HasTotp ? OwnerAuthMethod.PasswordTotp : OwnerAuthMethod.Password;
        if (recoveryWay)
        {
            var wayCounter = check == OwnerPasswordCheck.Wrong ? AuthThrottleCounters.RecoveryPathShadow : AuthThrottleCounters.RecoveryPath;
            var wayReservation = await throttle.ReserveAsync([wayCounter], [], now);
            reservation = reservation with { LockedScopes = [.. reservation.LockedScopes, .. wayReservation.LockedScopes] };
        }

        if (check == OwnerPasswordCheck.Wrong)
        {
            await recorder.RecordFailureAsync(SignInEventKind.SignIn, method, device, null, reservation);
            return Results.Unauthorized();
        }

        if (!await SecondFactorPassedAsync(owner, input, recoveryWay, secondFactor, factors, now, cancellationToken))
        {
            await recorder.RecordFailureAsync(SignInEventKind.SecondFactorRefused, method, device, null, reservation);
            return Results.Unauthorized();
        }

        var verifiedHash = owner.PasswordHash;
        if (check == OwnerPasswordCheck.CorrectRehashNeeded)
        {
            var rehashed = hasher.Hash(input.Password!);
            if (await owners.SavePasswordHashAsync(verifiedHash, rehashed))
            {
                verifiedHash = rehashed;
            }
        }

        if (await OpenSessionAsync(context, issuer, recorder, verifiedHash, SignInEventKind.SignIn, method, device, replaced) is { } failed)
        {
            return failed;
        }

        await throttle.ClearAsync(recoveryWay ? [.. counters, AuthThrottleCounters.RecoveryPath] : counters);
        await throttle.RememberGoodAddressAsync(AuthThrottleCounters.AddressKey(device.Ip), now, TimeSpan.FromDays(common.Auth.KnownAddressDays));
        return Results.NoContent();
    }

    public static async Task<IResult> SignOutAsync(
        HttpContext context, IOwnerSessionRepository sessions, SignInEventRecorder recorder, TimeProvider time,
        IOptions<KlacksCommonOptions> options)
    {
        if (await OwnerCookieSession.ReadAsync(context) is { } session
            && await sessions.RevokeAsync(session.Id, time.GetUtcNow().UtcDateTime))
        {
            await recorder.RecordAsync(SignInEventKind.SignOut, SignInEventOutcome.Succeeded, null, SignInDeviceReader.Read(context), session.Id);
        }

        await context.SignOutAsync(options.Value.Auth.SchemeName);
        return Results.NoContent();
    }

    /// <summary>Opens the session, sets the cookie and records the success.</summary>
    /// <returns>Null when the session was opened; 401 when the password changed meanwhile</returns>
    internal static async Task<IResult?> OpenSessionAsync(
        HttpContext context, OwnerSessionIssuer issuer, SignInEventRecorder recorder, string verifiedHash, SignInEventKind kind,
        OwnerAuthMethod method, SignInDevice device, Guid? replaced)
    {
        var opened = await issuer.OpenAsync(verifiedHash, method, device, replaced);
        if (opened is null)
        {
            return Results.Unauthorized();
        }

        await context.SignInOwnerAsync(opened.PlainToken);
        await recorder.RecordAsync(kind, SignInEventOutcome.Succeeded, method, device, opened.Id);
        return null;
    }

    /// <summary>
    /// Fail closed: without an authenticator nothing more is needed; with one, the authenticator code (its step stored as used, so it
    /// works once) or an unused recovery code (marked used) must pass. A recovery code is accepted only on the recovery way.
    /// </summary>
    private static async Task<bool> SecondFactorPassedAsync(
        OwnerAccount owner, LoginInput input, bool recoveryWay, OwnerSecondFactor secondFactor, IOwnerSecondFactorRepository factors,
        DateTime now, CancellationToken cancellationToken)
    {
        if (recoveryWay)
        {
            var stored = await secondFactor.MatchRecoveryCodeAsync(input.RecoveryCode, CancellationToken.None);
            return stored is not null && await factors.TryUseRecoveryCodeAsync(stored.Id, now);
        }

        if (!owner.HasTotp)
        {
            return true;
        }

        var step = secondFactor.MatchTotp(owner, input.Code, now);
        return step is not null && await factors.TryAcceptTotpStepAsync(step.Value);
    }
}