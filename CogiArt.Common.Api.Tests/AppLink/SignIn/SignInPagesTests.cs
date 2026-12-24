// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn;
using NUnit.Framework;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

[TestFixture]
public sealed class SignInPagesTests
{
    [TestCase("https://House.Example:443/", false, "https://house.example/allow")]
    [TestCase("http://127.0.0.1:5090/", false, "http://127.0.0.1:5090/allow")]
    [TestCase("http://127.0.0.1:5090/", true, null)]
    [TestCase("https://house.example/below/", false, null)]
    [TestCase("https://someone@house.example/", false, null)]
    [TestCase("nonsense", false, null)]
    public void The_house_page_is_a_plain_origin_and_the_fixed_path(string address, bool httpsOnly, string? expected) =>
        SignInPages.HouseAddress(address, httpsOnly).ShouldBe(expected);
}
