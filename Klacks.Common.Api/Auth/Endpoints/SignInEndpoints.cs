// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Auth.Accounts;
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
/// Sign-in and sign-out. The sign-in reads and checks the body first (400, never counted, never hashed), then counts the attempt on the
/// brake before the password hash is computed (429 with <c>Retry-After</c> when locked; the count is written before any cancellable
/// step), checks the password (401, the same answer for every wrong secret), opens a new session (the session of the cookie it came with
/// is revoked), clears its counters, remembers the address as known-good and sets the cookie. Every step after the count ignores the
/// request's cancellation. An owner with an authenticator must send a code (400 without one, before anything is counted) and never gets a
/// session from the password alone. The sign-out revokes the session of a valid cookie, deletes the cookie and is always 204.
/// </summary>
public static class SignInEndpoints
{
    public static async Task<IResult> SignInAsync(
        HttpRequest request, IOwnerAccountRepository owners, IOwnerPasswordHasher hasher, IAuthThrottleRepository throttle,
        OwnerSessionIssuer issuer, SignInEventRecorder recorder, TimeProvider time, IOptions<KlacksCommonOptions> options,
        IOptions<JsonOptions> json, CancellationToken cancellationToken)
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

        if (owner.HasTotp && string.IsNullOrEmpty(input!.Code) && string.IsNullOrEmpty(input.RecoveryCode))
        {
            return JsonRequestBody.Refused(AuthEndpointTexts.SecondFactorKey, AuthEndpointTexts.SecondFactorRequired);
        }

        var replaced = (await OwnerCookieSession.ReadAsync(context))?.Id;
        var device = SignInDeviceReader.Read(context);
        var counters = AuthThrottleCounters.ForPassword(device.Ip, common.Hosting.IsServer);
        var reservation = await throttle.ReservePasswordAsync(counters, time.GetUtcNow().UtcDateTime, common.Auth.StrikeBudgetPerLock);
        if (reservation.RetryAfter is { } wait)
        {
            return AuthResults.TooManyAttempts(context, wait);
        }

        var check = hasher.Verify(owner.PasswordHash, input!.Password!);
        if (check == OwnerPasswordCheck.Wrong)
        {
            await recorder.RecordFailureAsync(SignInEventKind.SignIn, OwnerAuthMethod.Password, device, null, reservation);
            return Results.Unauthorized();
        }

        if (!SecondFactorPassed(owner))
        {
            await recorder.RecordFailureAsync(SignInEventKind.SecondFactorRefused, OwnerAuthMethod.Password, device, null, reservation);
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

        var opened = await OpenSessionAsync(context, issuer, recorder, verifiedHash, SignInEventKind.SignIn, device, replaced);
        if (opened is not null)
        {
            return opened;
        }

        await throttle.ClearAsync(counters);
        await throttle.RememberGoodAddressAsync(
            AuthThrottleCounters.AddressKey(device.Ip), time.GetUtcNow().UtcDateTime, TimeSpan.FromDays(common.Auth.KnownAddressDays));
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

    /// <summary>
    /// Fail closed: an owner with an authenticator never gets a session from the password alone. The second-factor check does not exist
    /// yet, so every attempt of such an owner is refused like a wrong code.
    /// </summary>
    private static bool SecondFactorPassed(OwnerAccount owner) => !owner.HasTotp;

    /// <summary>Opens the session, sets the cookie and records the success.</summary>
    /// <returns>Null when the session was opened; 401 when the password changed meanwhile</returns>
    internal static async Task<IResult?> OpenSessionAsync(
        HttpContext context, OwnerSessionIssuer issuer, SignInEventRecorder recorder, string verifiedHash, SignInEventKind kind,
        SignInDevice device, Guid? replaced)
    {
        var opened = await issuer.OpenAsync(verifiedHash, OwnerAuthMethod.Password, device, replaced);
        if (opened is null)
        {
            return Results.Unauthorized();
        }

        await context.SignInOwnerAsync(opened.PlainToken);
        await recorder.RecordAsync(kind, SignInEventOutcome.Succeeded, OwnerAuthMethod.Password, device, opened.Id);
        return null;
    }
}