// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Protocol;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

[TestFixture]
public class AppLinkReturnOriginTests
{
    [TestCase("https://App.Example.Test/", "https://app.example.test")]
    [TestCase("https://app.example.test:443", "https://app.example.test")]
    [TestCase("https://app.example.test:8443", "https://app.example.test:8443")]
    [TestCase("https://b\u00fccher.example", "https://xn--bcher-kva.example")]
    [TestCase("http://127.0.0.1:5090", "http://127.0.0.1:5090")]
    [TestCase("http://[::1]:5090/", "http://[::1]:5090")]
    [TestCase("http://LocalHost:80", "http://localhost")]
    public void An_origin_is_stored_as_a_browser_spells_it(string entered, string stored) =>
        AppLinkReturnOrigin.Normalize(entered).ShouldBe(stored);

    [TestCase("http://app.example.test")]
    [TestCase("http://127.0.0.2:5090")]
    [TestCase("https://app.example.test/start")]
    [TestCase("https://app.example.test/?next=x")]
    [TestCase("https://app.example.test/#x")]
    [TestCase("https://someone@app.example.test")]
    [TestCase("ftp://app.example.test")]
    [TestCase("app.example.test")]
    [TestCase("")]
    [TestCase(null)]
    public void Anything_else_is_no_return_origin(string? entered) => AppLinkReturnOrigin.Normalize(entered).ShouldBeNull();
}
