// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>What a call to the source says about itself to the handlers of its client.</summary>
internal static class AppLinkRequestOptions
{
    /// <summary>The call pairs, signs in or carries the token of an attested link: the source is on this machine.</summary>
    internal static readonly HttpRequestOptionsKey<bool> ThisMachineOnly = new("kc-app-link-this-machine-only");
}
