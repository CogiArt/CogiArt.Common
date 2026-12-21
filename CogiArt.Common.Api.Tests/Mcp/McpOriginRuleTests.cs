// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Auth;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// By default any <c>Origin</c> is refused, whatever its value (also <c>null</c> and an empty one); with the allow-list mode a listed
/// origin passes (letter case ignored) and any other is refused; a request without the header always passes.
/// </summary>
[TestFixture]
public class McpOriginRuleTests
{
    [TestCase("https://evil.example")]
    [TestCase("null")]
    [TestCase("")]
    [TestCase("https://tool.example")]
    public void By_default_every_origin_is_refused(string origin) =>
        McpOriginRule.IsRefused(Request(origin), new KcMcpOptions()).ShouldBeTrue();

    [Test]
    public void Without_an_origin_the_request_passes() => McpOriginRule.IsRefused(Request(null), new KcMcpOptions()).ShouldBeFalse();

    [TestCase("https://tool.example", false)]
    [TestCase("HTTPS://TOOL.EXAMPLE", false)]
    [TestCase("https://tool.example:444", true)]
    [TestCase("https://evil.example", true)]
    [TestCase("null", true)]
    public void The_allow_list_passes_only_listed_origins(string origin, bool refused)
    {
        var options = new KcMcpOptions { OriginMode = McpOriginMode.AllowList, AllowedOrigins = ["https://tool.example"] };

        McpOriginRule.IsRefused(Request(origin), options).ShouldBe(refused);
    }

    [Test]
    public void Two_origin_headers_are_refused_even_when_listed()
    {
        var options = new KcMcpOptions { OriginMode = McpOriginMode.AllowList, AllowedOrigins = ["https://tool.example"] };
        var request = new DefaultHttpContext().Request;
        request.Headers.Origin = new Microsoft.Extensions.Primitives.StringValues(["https://tool.example", "https://tool.example"]);

        McpOriginRule.IsRefused(request, options).ShouldBeTrue();
    }

    private static HttpRequest Request(string? origin)
    {
        var request = new DefaultHttpContext().Request;
        if (origin is not null)
        {
            request.Headers.Origin = origin;
        }

        return request;
    }
}
