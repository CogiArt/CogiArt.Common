// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// The fixed numbers and labels of the sign-in messages between a source and a linked app. Keys are derived from the link key as in
/// <see cref="Protocol.AppLinkCrypto"/>, with one label of its own for each of the three sealed answers. A seal proves that the server
/// at the other end of the link says so now; it does not prove who sat at the app or which window asked, that is the job of the
/// release value.
/// </summary>
public static class SignInProtocol
{
    public const int Version = 1;
    public const int ValueBytes = 32;

    /// <summary>The length of one value as unpadded Base64url text.</summary>
    public const int ValueTextLength = 43;

    public const string RequestPrefix = "cogiart-signin1";

    public const string ApprovalLabel = "cogiart/app-link/v1/sign-in-approval";
    public const string StatusLabel = "cogiart/app-link/v1/sign-in-status";
    public const string SignOffLabel = "cogiart/app-link/v1/sign-in-sign-off";
}
