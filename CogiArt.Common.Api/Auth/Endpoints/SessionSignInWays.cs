// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Sessions;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>The values of <c>signedInVia</c> in the answer of <c>GET api/session</c>.</summary>
public static class SessionSignInWays
{
    public const string Source = "Source";
    public const string Password = "Password";

    public const string EmergencyLink = "EmergencyLink";

    public static string? Of(ValidatedOwnerSession? session) => session?.AuthMethod switch
    {
        null => null,
        OwnerAuthMethod.Linked => Source,
        OwnerAuthMethod.EmergencyLink => EmergencyLink,
        _ => Password,
    };
}
