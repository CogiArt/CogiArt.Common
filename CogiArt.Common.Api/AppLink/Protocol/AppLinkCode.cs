// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace CogiArt.Common.Api.AppLink.Protocol;

/// <summary>
/// The link code the owner copies from the source to the linked app: the source's address and a random 256-bit secret, as
/// <c>cogiart-link1.&lt;address&gt;.&lt;secret&gt;</c> (both Base64url). The code is a secret; its string form hides it.
/// </summary>
public sealed class AppLinkCode
{
    private const string Prefix = "cogiart-link1";
    private const char Separator = '.';
    private const int PartCount = 3;
    private const int PrefixPart = 0;
    private const int AddressPart = 1;
    private const int SecretPart = 2;
    private const int MaxCodeLength = 1000;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private AppLinkCode(string address, byte[] secret)
    {
        Address = address;
        Secret = secret;
    }

    public string Address { get; }

    public byte[] Secret { get; }

    /// <param name="address">An address <see cref="AppLinkAddressRule"/> accepts</param>
    public static AppLinkCode Create(string address) =>
        new(
            AppLinkAddressRule.Normalize(address) ?? throw new ArgumentException("The address is not allowed.", nameof(address)),
            RandomNumberGenerator.GetBytes(AppLinkProtocol.SecretBytes));

    /// <returns>The code; null when the text is not a link code with an allowed address</returns>
    public static AppLinkCode? Parse(string? code)
    {
        var parts = code?.Trim() is { Length: <= MaxCodeLength } trimmed ? trimmed.Split(Separator) : [];
        if (parts.Length != PartCount || parts[PrefixPart] != Prefix || !Base64Url.IsValid(parts[AddressPart]) || !Base64Url.IsValid(parts[SecretPart]))
        {
            return null;
        }

        try
        {
            var address = AppLinkAddressRule.Normalize(StrictUtf8.GetString(Base64Url.DecodeFromChars(parts[AddressPart])));
            var secret = Base64Url.DecodeFromChars(parts[SecretPart]);
            return address is null || secret.Length != AppLinkProtocol.SecretBytes ? null : new AppLinkCode(address, secret);
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException)
        {
            return null;
        }
    }

    /// <returns>The text to copy</returns>
    public string Format() =>
        string.Join(Separator, Prefix, Base64Url.EncodeToString(Encoding.UTF8.GetBytes(Address)), Base64Url.EncodeToString(Secret));

    public override string ToString() => nameof(AppLinkCode);
}
