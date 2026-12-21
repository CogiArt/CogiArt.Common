// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The cookie helper: <c>__Host-</c>, Secure always, path /, no Domain in the server mode; plain name and Secure on https only locally;
/// HttpOnly and SameSite Strict in both; invalid base names refused.
/// </summary>
[TestFixture]
public class HostingCookiesTests
{
    [Test]
    public void The_server_mode_uses_a_host_cookie()
    {
        var builder = new CookieBuilder { Domain = "example.org", Path = "/app" };

        KcHostingCookies.Apply(builder, "session", KcHostingMode.Server);

        builder.Name.ShouldBe("__Host-session");
        builder.SecurePolicy.ShouldBe(CookieSecurePolicy.Always);
        builder.Path.ShouldBe("/");
        builder.Domain.ShouldBeNull();
        builder.HttpOnly.ShouldBeTrue();
        builder.SameSite.ShouldBe(SameSiteMode.Strict);
        var options = KcHostingCookies.Options(KcHostingMode.Server);
        (options.Secure, options.Path, options.Domain, options.HttpOnly, options.SameSite)
            .ShouldBe((true, "/", (string?)null, true, SameSiteMode.Strict));
        KcHostingCookies.Name("session", KcHostingMode.Server).ShouldBe("__Host-session");
    }

    [Test]
    public void The_local_mode_keeps_the_plain_name_and_secure_on_https_only()
    {
        var builder = new CookieBuilder();

        KcHostingCookies.Apply(builder, "session", KcHostingMode.Local);

        builder.Name.ShouldBe("session");
        builder.SecurePolicy.ShouldBe(CookieSecurePolicy.SameAsRequest);
        builder.Path.ShouldBe("/");
        builder.HttpOnly.ShouldBeTrue();
        builder.SameSite.ShouldBe(SameSiteMode.Strict);
        KcHostingCookies.Options(KcHostingMode.Local).Secure.ShouldBeFalse();
    }

    [TestCase("")]
    [TestCase(" ")]
    [TestCase("__Host-session")]
    [TestCase("__secure-session")]
    [TestCase("a b")]
    [TestCase("a;b")]
    public void An_invalid_base_name_is_refused(string baseName)
    {
        Should.Throw<ArgumentException>(() => KcHostingCookies.Name(baseName, KcHostingMode.Server)).Message
            .ShouldStartWith(KcHostingCookies.InvalidBaseNameMessage);
        Should.Throw<ArgumentException>(() => KcHostingCookies.Apply(new CookieBuilder(), baseName, KcHostingMode.Local));
    }
}
