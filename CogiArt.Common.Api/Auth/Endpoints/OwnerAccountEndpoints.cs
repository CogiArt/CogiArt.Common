// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.OwnProof;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>
/// The owner's own routes (signed in by the Auth cookie): the password change (fresh sign-in or own proof; a current password is counted on the
/// session's brake before it is hashed; 422 when wrong; the other sessions end) and the sign-in log (newest first, never a session id).
/// </summary>
public static class OwnerAccountEndpoints
{
    /// <summary>
    /// Runs before the proof is checked: a body the route would refuse anyway, a new password of the wrong length among them, does not
    /// use up the authenticator code. A request without a proof passes, so the route can ask for one.
    /// </summary>
    public static async ValueTask<object?> RefuseBeforeProofAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var request = context.HttpContext.Request;
        if (!OwnProofHeader.Read(request).Present)
        {
            return await next(context);
        }

        request.EnableBuffering();
        var json = context.HttpContext.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;
        var (input, refusal) = await JsonRequestBody.ReadAsync<PasswordChangeInput>(
            request, AuthEndpointTexts.MaxBodyBytes, json, AuthEndpointTexts.BodyKey, AuthEndpointTexts.BodyNotValid,
            context.HttpContext.RequestAborted);
        request.Body.Position = 0;
        if (refusal is not null)
        {
            return refusal;
        }

        return input!.NewPassword!.Length < OwnerPasswordRules.MinLength
            ? JsonRequestBody.Refused(AuthEndpointTexts.PasswordKey, AuthEndpointTexts.PasswordNotValid)
            : await next(context);
    }

    public static async Task<IResult> ChangePasswordAsync(
        HttpRequest request, IOwnerAccountRepository owners, IOwnerPasswordHasher hasher, IAuthThrottleRepository throttle,
        SignInEventRecorder recorder, TimeProvider time, IOptions<CogiArtCommonOptions> options, IOptions<JsonOptions> json,
        CancellationToken cancellationToken)
    {
        var context = request.HttpContext;
        if (OwnerSessionFeature.Of(context) is not { } session)
        {
            return Results.Unauthorized();
        }

        var (input, refusal) = await JsonRequestBody.ReadAsync<PasswordChangeInput>(
            request, AuthEndpointTexts.MaxBodyBytes, json.Value.SerializerOptions, AuthEndpointTexts.BodyKey, AuthEndpointTexts.BodyNotValid,
            cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        if (input!.NewPassword!.Length < OwnerPasswordRules.MinLength)
        {
            return JsonRequestBody.Refused(AuthEndpointTexts.PasswordKey, AuthEndpointTexts.PasswordNotValid);
        }

        // With the own proof the password was just verified on this request.
        if (input.CurrentPassword is null && !options.Value.Auth.OwnProofPerAction)
        {
            return JsonRequestBody.Refused(AuthEndpointTexts.BodyKey, AuthEndpointTexts.BodyNotValid);
        }

        var owner = await owners.FindAsync(cancellationToken);
        if (owner is null)
        {
            return Results.Unauthorized();
        }

        var device = SignInDeviceReader.Read(context);
        var counters = AuthThrottleCounters.ForPasswordChange(session.Id);
        var reservation = await throttle.ReserveAsync(counters, [], time.GetUtcNow().UtcDateTime);
        if (reservation.RetryAfter is { } wait)
        {
            return AuthResults.TooManyAttempts(context, wait);
        }

        if (input.CurrentPassword is { } current && hasher.Verify(owner.PasswordHash, current) == OwnerPasswordCheck.Wrong)
        {
            await recorder.RecordFailureAsync(SignInEventKind.PasswordChange, OwnerAuthMethod.Password, device, session.Id, reservation);
            return Results.UnprocessableEntity();
        }

        if (!await owners.SavePasswordAsync(
                OwnProofGate.CredentialVersionOf(context, owner), hasher.Hash(input.NewPassword), time.GetUtcNow().UtcDateTime, session.Id))
        {
            return Results.Conflict();
        }

        await throttle.ClearAsync(counters);
        await recorder.RecordAsync(SignInEventKind.PasswordChange, SignInEventOutcome.Succeeded, OwnerAuthMethod.Password, device, session.Id);
        return Results.NoContent();
    }

    public static async Task<IResult> ResetStandsAsync(
        ISignInEventRepository events, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var recent = await events.HasRecentResetAsync(SignInEventDefaults.ResetToldWithin, cancellationToken);
        return Results.Json(new SignInResetState(recent), json.Value.SerializerOptions);
    }

    public static async Task<IResult> ListEventsAsync(
        HttpContext context, ISignInEventRepository events, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var current = OwnerSessionFeature.Of(context)?.Id;
        var result = await events.ListAsync(1, SignInEventDefaults.MaxShown, cancellationToken);
        var important = await events.ListImportantAsync(SignInEventDefaults.MaxImportantShown, cancellationToken);
        return Results.Json(
            new SignInEventItemPage(Items(result.Items, current), result.TotalCount, Items(important, current)),
            json.Value.SerializerOptions);
    }

    private static List<SignInEventItem> Items(IReadOnlyList<SignInEvent> entries, Guid? current) =>
    [
        .. entries.Select(entry => new SignInEventItem(
            entry.OccurredUtc, (int)entry.Kind, (int)entry.Outcome, (int?)entry.Method, entry.Ip, (int)entry.DevicePlatform,
            (int)entry.DeviceBrowser, current is not null && entry.SessionId == current)),
    ];
}