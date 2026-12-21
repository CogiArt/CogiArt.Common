// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;

namespace CogiArt.Common.Demo.Api;

/// <summary>
/// Keeps the demo off a real address (its fake speech, cleanup and LLM services answer without a sign-in, and it is no product): in the
/// server mode the demo starts only when the host of the public origin is a reserved example name (<c>example.org</c>, <c>example.com</c> or a host below them).
/// </summary>
public static class DemoServerGuard
{
    public const string RefusedMessage =
        "The demo's fake services answer without a sign-in; in the server mode the demo starts only with a Hosting:PublicOrigin below example.org or example.com.";

    private static readonly string[] ExampleDomains = ["example.org", "example.com"];
    private const char LabelSeparator = '.';

    /// <param name="hosting">The demo's hosting options</param>
    public static void EnsureSafe(KcHostingOptions hosting)
    {
        if (hosting.IsServer && !IsExampleHost(KcPublicOriginRule.HostOf(hosting.PublicOrigin)))
        {
            throw new InvalidOperationException(RefusedMessage);
        }
    }

    private static bool IsExampleHost(string? host) =>
        host is not null && ExampleDomains.Any(domain =>
            string.Equals(host, domain, StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(LabelSeparator + domain, StringComparison.OrdinalIgnoreCase));
}
