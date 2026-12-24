// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Text;
using CogiArt.Common.Api.Auth.Accounts;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>The body of <c>POST api/session/password</c>. The string form prints no member.</summary>
/// <param name="CurrentPassword">The password in use; may be left out when the request carries the own proof, which has it</param>
/// <param name="NewPassword">The new password</param>
public sealed record PasswordChangeInput(
    [property: StringLength(OwnerPasswordRules.MaxLength, MinimumLength = 1)] string? CurrentPassword,
    [property: Required, MaxLength(OwnerPasswordRules.MaxLength)] string? NewPassword)
{
    private bool PrintMembers(StringBuilder builder) => false;
}