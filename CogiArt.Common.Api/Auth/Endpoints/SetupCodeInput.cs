// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Common.Api.Auth.Setup;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>The body of <c>POST api/session/setup/code</c>. The string form prints no member.</summary>
/// <param name="SetupCode">The one-time setup code as shown (groups, any case)</param>
public sealed record SetupCodeInput([property: Required, MaxLength(SetupCodeRules.MaxInputLength)] string? SetupCode)
{
    public override string ToString() => nameof(SetupCodeInput);
}