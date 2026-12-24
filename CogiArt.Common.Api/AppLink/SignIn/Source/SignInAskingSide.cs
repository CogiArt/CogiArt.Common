// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Protocol;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>
/// From where a yes is asked: exactly one of <see cref="SignInApproveInput.Way"/> (the answer goes to the stored return address) and
/// <see cref="SignInApproveInput.AskingOrigin"/> (the client shell says which window asked; it must be the stored return origin).
/// </summary>
internal static class SignInAskingSide
{
    internal const string BrowserWay = "browser";

    /// <param name="input">What the source's page sent</param>
    /// <returns>Null when exactly one asking side is named, else the reason</returns>
    internal static string? FormRefusal(SignInApproveInput input) =>
        (input.Way, input.AskingOrigin) switch
        {
            (null, null) => SignInApproveReasons.UpdateShell,
            (BrowserWay, null) or (null, not null) => null,
            _ => SignInApproveReasons.NotAllowed,
        };

    /// <param name="input">What the source's page sent; it passed <see cref="FormRefusal"/></param>
    /// <param name="returnOrigin">The return origin stored with the link</param>
    /// <returns>Null when the asking side belongs to the link, else the reason</returns>
    internal static string? LinkRefusal(SignInApproveInput input, string? returnOrigin)
    {
        if (returnOrigin is null || !string.Equals(AppLinkReturnOrigin.Normalize(returnOrigin), returnOrigin, StringComparison.Ordinal))
        {
            return SignInApproveReasons.NoReturnOrigin;
        }

        return input.AskingOrigin is null || string.Equals(input.AskingOrigin, returnOrigin, StringComparison.Ordinal)
            ? null
            : SignInApproveReasons.WrongApp;
    }
}
