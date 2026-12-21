// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Text;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Setup;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>The body of <c>POST api/session/setup</c>. The string form prints no member.</summary>
/// <param name="Password">The owner's new password</param>
/// <param name="SetupCode">The one-time setup code, when one is required</param>
/// <param name="EnrolmentId">The pending authenticator enrolment of the setup (server mode)</param>
/// <param name="Code">The first authenticator code of that enrolment</param>
public sealed record SetupInput(
    [property: Required, MaxLength(OwnerPasswordRules.MaxLength)] string? Password,
    [property: MaxLength(SetupCodeRules.MaxInputLength)] string? SetupCode = null,
    [property: MaxLength(AuthFieldLimits.SecondFactorInputLength)] string? EnrolmentId = null,
    [property: MaxLength(AuthFieldLimits.SecondFactorInputLength)] string? Code = null)
{
    private bool PrintMembers(StringBuilder builder) => false;
}