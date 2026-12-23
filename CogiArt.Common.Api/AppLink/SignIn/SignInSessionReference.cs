// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// The random reference to the source's session behind a derived session: neither that session's cookie nor its id. It is created by
/// the source with a yes and accepted only on the link it was created for.
/// </summary>
public static class SignInSessionReference
{
    public static string Create() => Base64Url.EncodeToString(SignInRandomValue.Create());

    public static bool IsValid(string? text) => SignInRandomValue.Decode(text) is not null;

    /// <returns>The lower-case hex SHA-256, the form the source stores</returns>
    public static string Hash(string reference) =>
        SignInRandomValue.Hash(
            SignInRandomValue.Decode(reference) ?? throw new ArgumentException("Not a session reference.", nameof(reference)));
}
