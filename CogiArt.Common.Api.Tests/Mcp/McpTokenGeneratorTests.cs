// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using CogiArt.Common.Api.Mcp.Tokens;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// A token is the app's prefix and 32 random bytes in Base64url (43 characters); only its lower-case hex SHA-256 is stored, the last four
/// characters are shown in the list. The shape check refuses anything that cannot be a token before it is hashed, and the string form
/// of a generated token never shows the token itself.
/// </summary>
[TestFixture]
public class McpTokenGeneratorTests
{
    private const string Prefix = "test_mcp_";

    [Test]
    public void A_token_is_the_prefix_and_43_base64url_characters()
    {
        var generated = McpTokenGenerator.Generate(Prefix);

        generated.PlainKey.ShouldStartWith(Prefix);
        generated.PlainKey.Length.ShouldBe(Prefix.Length + 43);
        generated.PlainKey[Prefix.Length..].ShouldMatch("^[A-Za-z0-9_-]{43}$");
        McpTokenGenerator.IsWellFormed(generated.PlainKey, Prefix).ShouldBeTrue();
    }

    [Test]
    public void The_hash_is_the_lower_hex_sha256_and_the_suffix_the_last_four_characters()
    {
        var generated = McpTokenGenerator.Generate(Prefix);

        generated.Hash.ShouldBe(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(generated.PlainKey))));
        McpTokenGenerator.Hash(generated.PlainKey).ShouldBe(generated.Hash);
        generated.DisplaySuffix.ShouldBe(generated.PlainKey[^4..]);
    }

    [Test]
    public void Two_tokens_differ() => McpTokenGenerator.Generate(Prefix).PlainKey.ShouldNotBe(McpTokenGenerator.Generate(Prefix).PlainKey);

    [Test]
    public void The_string_form_never_shows_the_token_or_its_hash()
    {
        var generated = McpTokenGenerator.Generate(Prefix);

        generated.ToString().ShouldNotContain(generated.PlainKey);
        generated.ToString().ShouldNotContain(generated.Hash);
    }

    [TestCase("")]
    [TestCase("test_mcp_")]
    [TestCase("other_mcp_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [TestCase("test_mcp_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [TestCase("test_mcp_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [TestCase("test_mcp_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    [TestCase("test_mcp_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA+")]
    [TestCase("tset_mcp_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [TestCase("TEST_MCP_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void A_string_of_another_shape_is_not_well_formed(string candidate) =>
        McpTokenGenerator.IsWellFormed(candidate, Prefix).ShouldBeFalse();
}
