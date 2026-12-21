// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Text;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>The body of the routes that take one authenticator code. The string form prints no member.</summary>
/// <param name="Code">The authenticator code</param>
public sealed record CodeInput([property: MaxLength(AuthFieldLimits.SecondFactorInputLength)] string? Code = null)
{
    private bool PrintMembers(StringBuilder builder) => false;
}