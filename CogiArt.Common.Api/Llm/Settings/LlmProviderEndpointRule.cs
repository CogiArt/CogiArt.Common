// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Endpoints;

namespace CogiArt.Common.Api.Llm.Settings;

/// <summary>
/// The one rule for where an LLM provider may be called, so a key is never sent over an unencrypted or odd connection.
/// Allowed: an absolute https URL; an absolute http URL to this machine (localhost, 127.0.0.1, ::1); an absolute http URL to
/// another host when the provider needs no key and no key is stored or being stored, or, when the app allows it
/// (<c>allowKeyOverPlainHttp</c>), also with a key. Never allowed: other schemes, relative or empty URLs, and URLs with user info.
/// The rule never refuses a host because it is in a private network. Services read the app's switch through
/// <see cref="LlmEndpointPolicy"/>; the three-argument form is the rule without the switch.
/// </summary>
public static class LlmProviderEndpointRule
{
    /// <param name="baseUrl">The endpoint the provider would be called at</param>
    /// <param name="requiresApiKey">Whether the provider needs a key to work</param>
    /// <param name="hasApiKey">Whether a key is stored, or is being stored in the same change</param>
    public static bool IsAllowed(string? baseUrl, bool requiresApiKey, bool hasApiKey) =>
        IsAllowed(baseUrl, requiresApiKey, hasApiKey, allowKeyOverPlainHttp: false);

    /// <param name="baseUrl">The endpoint the provider would be called at</param>
    /// <param name="requiresApiKey">Whether the provider needs a key to work</param>
    /// <param name="hasApiKey">Whether a key is stored, or is being stored in the same change</param>
    /// <param name="allowKeyOverPlainHttp">True when the app allows a key over plain http to another machine</param>
    public static bool IsAllowed(string? baseUrl, bool requiresApiKey, bool hasApiKey, bool allowKeyOverPlainHttp)
    {
        if (string.IsNullOrWhiteSpace(baseUrl)
            || !Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri)
            || !string.IsNullOrEmpty(uri.UserInfo))
        {
            return false;
        }

        if (uri.Scheme == Uri.UriSchemeHttps)
        {
            return true;
        }

        return uri.Scheme == Uri.UriSchemeHttp
            && (IsThisMachine(uri.DnsSafeHost) || allowKeyOverPlainHttp || (!requiresApiKey && !hasApiKey));
    }

    /// <summary>
    /// True when both URLs are absolute and name the same scheme, host and port (path and case do not matter).
    /// </summary>
    /// <param name="storedBaseUrl">The endpoint stored today; null or unparsable counts as different</param>
    /// <param name="newBaseUrl">The endpoint the change would store</param>
    public static bool IsSameEndpoint(string? storedBaseUrl, string? newBaseUrl) =>
        Uri.TryCreate(storedBaseUrl, UriKind.Absolute, out var stored)
        && Uri.TryCreate(newBaseUrl, UriKind.Absolute, out var changed)
        && stored.Scheme == changed.Scheme
        && stored.Port == changed.Port
        && string.Equals(stored.DnsSafeHost, changed.DnsSafeHost, StringComparison.OrdinalIgnoreCase);

    /// <param name="host">The host of an address, without brackets</param>
    public static bool IsThisMachine(string host) => LocalMachineHostRule.IsThisMachine(host);
}