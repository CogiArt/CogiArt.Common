// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// The owner's sign-in of the MCP test hosts (standing in for an app's cookie): a request with the header <see cref="Header"/> signs in
/// as that owner id; without it the challenge is a plain 401.
/// </summary>
internal sealed class TestOwnerAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    internal const string SchemeName = "TestOwner";
    internal const string Header = "X-Test-Owner";
    internal const string OwnerClaim = "test-owner";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var owner = Request.Headers[Header].ToString();
        if (owner.Length == 0)
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(OwnerClaim, owner)], SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }
}
