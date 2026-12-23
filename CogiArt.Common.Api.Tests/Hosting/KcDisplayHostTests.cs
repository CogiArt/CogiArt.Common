// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

[TestFixture]
public class KcDisplayHostTests
{
    [TestCase("https://api.openai.com/v1/", "api.openai.com")]
    [TestCase("http://127.0.0.1:11434/v1/", "127.0.0.1:11434")]
    [TestCase("https://[::1]:8443/", "[::1]:8443")]
    public void Names_host_and_port(string address, string shown) => KcDisplayHost.Of(address).ShouldBe(shown);

    [Test]
    public void Shows_letters_of_another_script_as_what_they_are()
    {
        var shown = KcDisplayHost.Of("https://api.\u043Epenai.com/v1/");

        shown.ShouldStartWith("api.xn--");
        shown.ShouldEndWith(".com");
    }

    [TestCase(null)]
    [TestCase("no address")]
    public void Names_nothing_without_an_address(string? address) => KcDisplayHost.Of(address).ShouldBeEmpty();
}
