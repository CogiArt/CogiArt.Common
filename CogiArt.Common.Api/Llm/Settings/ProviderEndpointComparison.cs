// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Settings;

/// <summary>
/// How the provider discovery decides that two endpoints are the same: after trimming, without regard to letter case and with a
/// trailing slash (<see cref="Comparable"/>), or the same host (<see cref="HostOf"/>).
/// </summary>
public static class ProviderEndpointComparison
{
    private const string PathSeparator = "/";

    public static string Comparable(string baseUrl)
    {
        var trimmed = baseUrl.Trim();
        return trimmed.EndsWith(PathSeparator, StringComparison.Ordinal) ? trimmed : trimmed + PathSeparator;
    }

    public static string? HostOf(string baseUrl) =>
        Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri) ? uri.Host : null;
}