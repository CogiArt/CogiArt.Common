// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Text;
using CogiArt.Common.Api.Auth.Accounts;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>The body of <c>POST api/session/login</c>. The string form prints no member.</summary>
/// <param name="Password">The owner's password</param>
/// <param name="Code">The authenticator code, when the owner has one</param>
/// <param name="RecoveryCode">A recovery code instead of the authenticator code</param>
public sealed record LoginInput(
    [property: Required, StringLength(OwnerPasswordRules.MaxLength, MinimumLength = 1)] string? Password,
    [property: MaxLength(AuthFieldLimits.SecondFactorInputLength)] string? Code = null,
    [property: MaxLength(AuthFieldLimits.SecondFactorInputLength)] string? RecoveryCode = null)
{
    private bool PrintMembers(StringBuilder builder) => false;
}