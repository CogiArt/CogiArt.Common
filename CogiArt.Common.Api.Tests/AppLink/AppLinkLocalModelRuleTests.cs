// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using NUnit.Framework;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

[TestFixture]
public class AppLinkLocalModelRuleTests
{
    [TestCase(null, false)]
    [TestCase("not an address", false)]
    [TestCase("http://localhost:11434/v1/", true)]
    [TestCase("http://127.0.0.1:8080/", true)]
    [TestCase("http://[::1]:8080/", true)]
    [TestCase("http://192.168.1.20:11434/", true)]
    [TestCase("http://10.1.2.3/", true)]
    [TestCase("http://100.101.102.103:11434/", true)]
    [TestCase("http://169.254.10.20/", true)]
    [TestCase("http://[fd00::1]/", true)]
    [TestCase("http://modelbox:11434/", true)]
    [TestCase("http://modelbox.local/", true)]
    [TestCase("https://93.184.216.34/v1/", false)]
    [TestCase("https://[2606:4700::1111]/v1/", false)]
    [TestCase("https://api.example.com/v1/", false)]
    public void Local_means_this_machine_or_an_address_that_is_not_public(string? address, bool local) =>
        AppLinkLocalModelRule.IsLocal(address).ShouldBe(local);
}
