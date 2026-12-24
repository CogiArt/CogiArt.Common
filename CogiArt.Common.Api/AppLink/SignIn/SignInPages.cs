// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Protocol;

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// The two pages a sign-in in a plain browser moves between. Their addresses are built from a stored origin only, never from anything a
/// request says.
/// </summary>
public static class SignInPages
{
    /// <summary>The page of the source that asks for the yes.</summary>
    public const string HousePath = "/allow";

    /// <summary>The page of every linked app the browser comes back to.</summary>
    public const string ReturnPath = "/from-house";

    /// <param name="sourceAddress">The address in the app's own link</param>
    /// <param name="httpsOnly">The server mode</param>
    /// <returns>The address of the source's page; null when the source is not reached at a plain origin</returns>
    public static string? HouseAddress(string sourceAddress, bool httpsOnly) =>
        AppLinkReturnOrigin.Normalize(sourceAddress, httpsOnly) is { } origin ? origin + HousePath : null;

    /// <param name="returnOrigin">The return origin the source stored with the link</param>
    public static string ReturnAddress(string returnOrigin) => returnOrigin + ReturnPath;
}
