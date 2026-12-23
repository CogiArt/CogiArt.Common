// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core.Endpoints;

/// <summary>
/// Tells whether an absolute URI is an http or https address. <c>UriKind.Absolute</c> alone does not: a path (on Linux) and a
/// scheme-relative or UNC form are read as absolute <c>file</c> URIs.
/// </summary>
internal static class WebScheme
{
    /// <param name="uri">An absolute URI</param>
    public static bool Is(Uri uri) => uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;
}
