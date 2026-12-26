// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>
/// The fixed problem-details keys and texts of the session routes and the size limit of their bodies. A refusal names the field and the
/// rule only and never repeats a password or a code.
/// </summary>
public static class AuthEndpointTexts
{
    public const int MaxBodyBytes = 16 * 1024;
    public const string BodyKey = "Body";
    public const string BodyNotValid = "The request body is not valid.";
    public const string PasswordKey = "Password";
    public const string PasswordNotValid = "The password must have 12 to 128 characters.";
    public const string PageKey = "Page";
    public const string PageNotValid = "Page must be at least 1 and page size between 1 and 100.";
    public const string SecondFactorKey = "Code";
    public const string SecondFactorRequired = "An authenticator code or a recovery code is required.";
    public const string PasskeyNameKey = "Name";
    public const string PasskeyNameNotValid = "The name must have 1 to 64 characters.";
    public const string PasskeyLimitTitle = "limitReached";
    public const string NoStore = "no-store";
}