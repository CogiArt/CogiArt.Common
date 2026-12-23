// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// The second half of a yes: the source makes one with each yes, its page hands it to the window that asked, and the collection
/// needs it besides the verifier. Alone it opens nothing.
/// The source or the linked app stores only <see cref="Hash"/>; the value itself is never stored or logged, and the string form
/// hides it.
/// </summary>
public sealed class SignInReleaseValue
{
    private readonly byte[] value;

    private SignInReleaseValue(byte[] value) => this.value = value;

    public static SignInReleaseValue Create() => new(SignInRandomValue.Create());

    /// <returns>The value; null when the text is not exactly one value</returns>
    public static SignInReleaseValue? Parse(string? text) => SignInRandomValue.Decode(text) is { } value ? new SignInReleaseValue(value) : null;

    /// <returns>The secret text to hand over</returns>
    public string Format() => Base64Url.EncodeToString(value);

    /// <returns>The lower-case hex SHA-256, the form to store</returns>
    public string Hash() => SignInRandomValue.Hash(value);

    public bool Matches(string? storedHash) => SignInRandomValue.Matches(value, storedHash);

    public override string ToString() => nameof(SignInReleaseValue);
}
