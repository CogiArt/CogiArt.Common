// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>The one wire text of each <see cref="SignInKind"/>.</summary>
public static class SignInKinds
{
    public const string Open = "open";
    public const string Confirm = "confirm";
    public const string Fresh = "fresh";
    public const int MaxLength = 7;

    public static string Text(SignInKind kind) =>
        kind switch
        {
            SignInKind.Open => Open,
            SignInKind.Confirm => Confirm,
            SignInKind.Fresh => Fresh,
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

    /// <returns>The kind; null for anything but the exact wire text</returns>
    public static SignInKind? Parse(string? text) =>
        text switch
        {
            Open => SignInKind.Open,
            Confirm => SignInKind.Confirm,
            Fresh => SignInKind.Fresh,
            _ => null,
        };
}
