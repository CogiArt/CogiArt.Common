// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Mcp.Auth;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// The brake key: a remote address is its own key whatever token it sends; on loopback a well-formed token gets a key of its own that
/// shows neither the token nor its stored hash, the same token always the same key; without a token loopback keeps the address.
/// </summary>
[TestFixture]
public class McpClientAddressTests
{
    private const string Token = "test_mcp_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
    private const string OtherToken = "test_mcp_BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB";

    [Test]
    public void A_remote_address_is_the_key_whatever_token_it_sends()
    {
        var context = Context("203.0.113.10");

        McpClientAddress.KeyOf(context, Token).ShouldBe("203.0.113.10");
        McpClientAddress.KeyOf(context, null).ShouldBe("203.0.113.10");
    }

    [TestCase("127.0.0.1")]
    [TestCase("127.4.5.6")]
    [TestCase("::1")]
    [TestCase("::ffff:127.0.0.1")]
    public void On_loopback_each_token_has_its_own_key_without_token_or_hash(string address)
    {
        var context = Context(address);

        var key = McpClientAddress.KeyOf(context, Token);

        key.ShouldNotBe(McpClientAddress.KeyOf(context, null));
        key.ShouldNotBe(McpClientAddress.KeyOf(context, OtherToken));
        key.ShouldBe(McpClientAddress.KeyOf(context, Token));
        key.ShouldNotContain(Token);
        key.ShouldNotContain(McpTokenGenerator.Hash(Token)[..16]);
    }

    [Test]
    public void Without_an_address_the_shared_key_stays()
    {
        var context = new DefaultHttpContext();

        McpClientAddress.KeyOf(context, Token).ShouldBe(McpClientAddress.Unknown);
    }

    private static DefaultHttpContext Context(string address)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(address);
        return context;
    }
}
