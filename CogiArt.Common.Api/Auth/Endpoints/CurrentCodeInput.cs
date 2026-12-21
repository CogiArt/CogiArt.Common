// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Text;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>The body of the routes that may need a current code of the authenticator in use. The string form prints no member.</summary>
/// <param name="CurrentCode">A current code of the authenticator in use</param>
public sealed record CurrentCodeInput([property: MaxLength(AuthFieldLimits.SecondFactorInputLength)] string? CurrentCode = null)
{
    private bool PrintMembers(StringBuilder builder) => false;
}