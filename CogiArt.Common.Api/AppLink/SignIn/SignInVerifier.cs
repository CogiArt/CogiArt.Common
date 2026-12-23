// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// The linked app's secret of one attempt: its server keeps it, the request carries only its hash, and it is sent to the source
/// with the collection of the yes.
/// The source or the linked app stores only <see cref="Hash"/>; the value itself is never stored or logged, and the string form
/// hides it.
/// </summary>
public sealed class SignInVerifier
{
    private readonly byte[] value;

    private SignInVerifier(byte[] value) => this.value = value;

    public static SignInVerifier Create() => new(SignInRandomValue.Create());

    /// <returns>The value; null when the text is not exactly one value</returns>
    public static SignInVerifier? Parse(string? text) => SignInRandomValue.Decode(text) is { } value ? new SignInVerifier(value) : null;

    /// <returns>The secret text to hand over</returns>
    public string Format() => Base64Url.EncodeToString(value);

    /// <returns>The lower-case hex SHA-256, the form to store</returns>
    public string Hash() => SignInRandomValue.Hash(value);

    public bool Matches(string? storedHash) => SignInRandomValue.Matches(value, storedHash);

    public override string ToString() => nameof(SignInVerifier);
}
