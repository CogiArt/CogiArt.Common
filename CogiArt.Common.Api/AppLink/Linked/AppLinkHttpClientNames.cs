// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The name of the client the linked side talks to its source with.</summary>
public static class AppLinkHttpClientNames
{
    public const string Source = "kc-app-link";

    /// <summary>A connection pool of its own for the calls that may not leave this machine (the server mode).</summary>
    public const string SourceOfThisServer = "kc-app-link-this-server";
}
