// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Auth.Accounts;
using Klacks.Common.Api.Auth.Sessions;
using Klacks.Common.Api.Auth.Setup;
using Klacks.Common.Api.Auth.SignInLog;
using Klacks.Common.Api.Auth.Web;
using Klacks.Common.Api.Core;
using Klacks.Common.Api.Core.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Klacks.Common.Api.Auth.Endpoints;

/// <summary>
/// The first setup: <c>POST api/session/setup/code</c> checks the one-time setup code alone (204, 403 wrong, 429 blocked, 404 when no
/// code is needed or the owner exists), <c>POST api/session/setup</c> creates the owner (password length first, then the setup code),
/// retires the code and signs the owner in (204). A second setup is 409 (404 in the server mode, which names nothing).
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
        SignInEventRecorder recorder, TimeProvider time, IOptions<KlacksCommonOptions> options, IOptions<JsonOptions> json,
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
        if (await owners.FindAsync(cancellationToken) is not null)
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

        if (common.Auth.NeedsAuthenticatorAtSetup(common.Hosting))
        {
            return JsonRequestBody.Refused(AuthEndpointTexts.SecondFactorKey, AuthEndpointTexts.SecondFactorRequired);
        }

        var now = time.GetUtcNow().UtcDateTime;
        var hash = hasher.Hash(input.Password);
        var owner = new OwnerAccount { Id = SingleOwnerId.OwnerId, PasswordHash = hash, CreatedUtc = now, PasswordChangedUtc = now };
        if (!await owners.TryAddAsync(owner, []))
        {
            return common.Hosting.IsServer ? Results.NotFound() : Results.Conflict();
        }

        gate.Retire();
        return await SignInEndpoints.OpenSessionAsync(
            request.HttpContext, issuer, recorder, hash, SignInEventKind.Setup, SignInDeviceReader.Read(request.HttpContext), null)
            ?? Results.NoContent();
    }

    private static IResult? CodeRefusal(HttpContext context, SetupCodeVerdict verdict) => verdict.Result switch
    {
        SetupCodeCheck.Accepted => null,
        SetupCodeCheck.Blocked => AuthResults.TooManyAttempts(context, verdict.RetryAfter ?? TimeSpan.FromMinutes(SetupCodeRules.BlockMinutes)),
        _ => Results.StatusCode(StatusCodes.Status403Forbidden),
    };
}