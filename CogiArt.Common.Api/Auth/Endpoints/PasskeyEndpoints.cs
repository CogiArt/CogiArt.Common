// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.OwnProof;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Core.Notices;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>
/// The passkey routes (mapped only with <see cref="KcAuthOptions.PasskeyOrigin"/>): the list; adding one, which starts with password and
/// code and ends with the browser's answer to the challenge of the same session; removing one, with password and code; and the challenge
/// for confirming one request. Every change is written to the sign-in log and told to the owner.
/// </summary>
public static class PasskeyEndpoints
{
    public static async Task<IResult> ListAsync(
        HttpContext http, IOwnerPasskeyRepository passkeys, IOptions<CogiArtCommonOptions> options, IOptions<JsonOptions> json) =>
        Results.Json(
            new PasskeyListResponse(
                options.Value.Auth.PasskeyOrigin!, PasskeyDefaults.MaxPasskeys,
                (await passkeys.ListAsync(http.RequestAborted)).Select(ItemOf).ToList()),
            json.Value.SerializerOptions);

    public static async Task<IResult> StartAddingAsync(
        HttpContext http, IOwnerAccountRepository owners, IOwnerPasskeyRepository passkeys, PasskeyRelyingParty relyingParty,
        PasskeyChallengeStore challenges, TimeProvider time, IOptions<JsonOptions> json)
    {
        if (OwnerSessionFeature.Of(http) is not { } session || await owners.FindAsync(http.RequestAborted) is not { } owner)
        {
            return Results.Unauthorized();
        }

        var waysBack = await passkeys.CountWaysBackAsync(http.RequestAborted);
        var known = await passkeys.ListAsync(http.RequestAborted);
        return known.Count >= PasskeyDefaults.MaxPasskeys
            ? LimitReached()
            : Challenge(
                challenges, time, json, session.Id, OwnProofGate.CredentialVersionOf(http, owner), waysBack, null,
                relyingParty.CreateRegistrationOptions(known));
    }

    public static async Task<IResult> AddAsync(
        HttpRequest request, IOwnerPasskeyRepository passkeys, PasskeyRelyingParty relyingParty, PasskeyChallengeStore challenges,
        SignInEventRecorder events, OwnerSecurityNotifier notifier, TimeProvider time, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        if (OwnerSessionFeature.Of(request.HttpContext) is not { } session)
        {
            return Results.Unauthorized();
        }

        var (input, refusal) = await ReadAsync<PasskeyCreateInput>(request, json, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        // Before the challenge is taken: a name that breaks a rule does not use it up.
        if (PasskeyRules.NormalizeName(input!.Name) is not { } name)
        {
            return JsonRequestBody.Refused(AuthEndpointTexts.PasskeyNameKey, AuthEndpointTexts.PasskeyNameNotValid);
        }

        var device = SignInDeviceReader.Read(request.HttpContext);
        if (challenges.Take(input.ChallengeId, session.Id, null) is not { } challenge
            || await relyingParty.VerifyRegistrationAsync(challenge.OptionsJson, input.Credential, cancellationToken) is not { } verified)
        {
            return await RefusedAsync(events, device, session.Id);
        }

        var passkey = new OwnerPasskey
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleOwnerId.OwnerId,
            CredentialId = verified.CredentialId,
            PublicKey = verified.PublicKey,
            UserHandle = verified.UserHandle,
            SignCount = verified.SignCount,
            Name = name,
            CreatedUtc = time.GetUtcNow().UtcDateTime,
        };
        switch (await passkeys.AddAsync(passkey, challenge.CredentialVersion, challenge.WaysBack, session.Id))
        {
            case PasskeyChange.Done:
                await events.RecordAsync(SignInEventKind.PasskeyAdded, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, device, session.Id);
                await notifier.TellAsync(passkey.Id, OwnerSecurityNoticeKind.PasskeyAdded, passkey.Name);
                return Results.Json(ItemOf(passkey), json.Value.SerializerOptions, statusCode: StatusCodes.Status201Created);
            case PasskeyChange.ChallengeEnded:
                return await RefusedAsync(events, device, session.Id);
            case PasskeyChange.LimitReached:
                return LimitReached();
            default:
                return await AuthResults.SessionChangedAsync(request.HttpContext, session.Id, cancellationToken);
        }
    }

    public static async Task<IResult> RemoveAsync(
        Guid id, HttpContext http, IOwnerAccountRepository owners, IOwnerPasskeyRepository passkeys, SignInEventRecorder events,
        OwnerSecurityNotifier notifier, TimeProvider time)
    {
        if (OwnerSessionFeature.Of(http) is not { } session || await owners.FindAsync(http.RequestAborted) is not { } owner)
        {
            return Results.Unauthorized();
        }

        var name = (await passkeys.ListAsync(http.RequestAborted)).FirstOrDefault(passkey => passkey.Id == id)?.Name ?? string.Empty;
        switch (await passkeys.RemoveAsync(id, OwnProofGate.CredentialVersionOf(http, owner), session.Id, time.GetUtcNow().UtcDateTime))
        {
            case PasskeyChange.Done:
                await events.RecordAsync(
                    SignInEventKind.PasskeyRemoved, SignInEventOutcome.Succeeded, OwnerAuthMethod.PasswordTotp, SignInDeviceReader.Read(http), session.Id);
                await notifier.TellAsync(Guid.NewGuid(), OwnerSecurityNoticeKind.PasskeyRemoved, name);
                return Results.NoContent();
            case PasskeyChange.NotFound:
                return Results.NotFound();
            default:
                return await AuthResults.SessionChangedAsync(http, session.Id, http.RequestAborted);
        }
    }

    public static async Task<IResult> StartProofAsync(
        HttpRequest request, IOwnerAccountRepository owners, IOwnerPasskeyRepository passkeys, PasskeyRelyingParty relyingParty,
        PasskeyChallengeStore challenges, TimeProvider time, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        if (OwnerSessionFeature.Of(request.HttpContext) is not { } session)
        {
            return Results.Unauthorized();
        }

        var (input, refusal) = await ReadAsync<PasskeyActionInput>(request, json, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        if (await owners.FindAsync(cancellationToken) is not { } owner)
        {
            return Results.Unauthorized();
        }

        var waysBack = await passkeys.CountWaysBackAsync(cancellationToken);
        var known = await passkeys.ListAsync(cancellationToken);
        return known.Count == 0
            ? Results.NotFound()
            : Challenge(
                challenges, time, json, session.Id, owner.CredentialVersion, waysBack, PasskeyAction.Of(input!.Method!, input.Path!, input.BodySha256),
                relyingParty.CreateAssertionOptions(known));
    }

    private static IResult Challenge(
        PasskeyChallengeStore challenges, TimeProvider time, IOptions<JsonOptions> json, Guid sessionId, long credentialVersion,
        int waysBack, PasskeyAction? action, string optionsJson)
    {
        var expires = time.GetUtcNow().UtcDateTime.AddMinutes(PasskeyDefaults.ChallengeMinutes);
        var id = challenges.Add(new PendingPasskeyChallenge(sessionId, credentialVersion, waysBack, action, optionsJson, expires));
        using var options = JsonDocument.Parse(optionsJson);
        return Results.Json(new PasskeyChallengeResponse(id, options.RootElement.Clone(), expires), json.Value.SerializerOptions);
    }

    private static async Task<IResult> RefusedAsync(SignInEventRecorder events, SignInDevice device, Guid sessionId)
    {
        await events.RecordAsync(SignInEventKind.PasskeyAdded, SignInEventOutcome.Failed, OwnerAuthMethod.Passkey, device, sessionId);
        return Results.Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: OwnProofTexts.PasskeyRefusedTitle);
    }

    private static IResult LimitReached() =>
        Results.Problem(statusCode: StatusCodes.Status409Conflict, title: AuthEndpointTexts.PasskeyLimitTitle);

    private static PasskeyItem ItemOf(OwnerPasskey passkey) => new(passkey.Id, passkey.Name, passkey.CreatedUtc, passkey.LastUsedUtc);

    private static Task<(TInput? Input, IResult? Refusal)> ReadAsync<TInput>(
        HttpRequest request, IOptions<JsonOptions> json, CancellationToken cancellationToken)
        where TInput : class =>
        JsonRequestBody.ReadAsync<TInput>(
            request, AuthEndpointTexts.MaxBodyBytes, json.Value.SerializerOptions, AuthEndpointTexts.BodyKey, AuthEndpointTexts.BodyNotValid,
            cancellationToken);
}
