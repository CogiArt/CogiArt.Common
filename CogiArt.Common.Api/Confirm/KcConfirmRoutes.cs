// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Confirm;

/// <summary>
/// The addresses of the confirmation: the page, which the user interface of the app serves, and its one endpoint.
/// </summary>
public static class KcConfirmRoutes
{
    public const string PagePrefix = "/modal";
    public const string Page = PagePrefix + "/confirm";
    public const string Item = "api/common/confirm/{reference}";

    internal const int MaxBodyBytes = 1024;
    internal const int MaxTagLength = 64;
    internal const string BodyKey = "Body";
    internal const string BodyNotValid = "The body is not valid.";
}
