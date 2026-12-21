// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Accounts;

/// <summary>
/// Length rules of the owner password, counted in .NET characters; no composition rules, the password is never trimmed.
/// </summary>
public static class OwnerPasswordRules
{
    public const int MinLength = 12;
    public const int MaxLength = 128;
}