// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.McpClient.Remote;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The scopes a server reports for the token (capability cogiart-common/token-scope): read leniently (anything unexpected is "not
/// reported", never an error), cleaned, stored as a JSON list that fits the column and read back.
/// </summary>
public class McpClientTokenScopesTests
{
    [Test]
    public void Missing_capabilities_or_key_are_not_reported()
    {
        McpClientTokenScopes.Read(null).ShouldBeNull();
        McpClientTokenScopes.Read(new ServerCapabilities()).ShouldBeNull();
        McpClientTokenScopes.Read(With(new JsonObject { ["other"] = 1 }, key: "x/other")).ShouldBeNull();
    }

    [Test]
    public void A_list_of_strings_is_read_as_sent_whether_node_or_element()
    {
        McpClientTokenScopes.Read(With(new JsonObject { [McpTokenScopeCapability.ScopesProperty] = new JsonArray("work", "all") }))
            .ShouldBe(["work", "all"]);
        McpClientTokenScopes.Read(With(JsonSerializer.SerializeToElement(new { scopes = new[] { "work" } }))).ShouldBe(["work"]);
        McpClientTokenScopes.Read(With(new JsonObject { [McpTokenScopeCapability.ScopesProperty] = new JsonArray() })).ShouldBe([]);
    }

    [TestCase("\"work\"")]
    [TestCase("[\"work\"]")]
    [TestCase("{\"scopes\":\"work\"}")]
    [TestCase("{\"scopes\":null}")]
    [TestCase("{}")]
    public void A_value_of_another_shape_is_not_reported(string json) =>
        McpClientTokenScopes.Read(With(JsonNode.Parse(json)!)).ShouldBeNull();

    [Test]
    public void Entries_are_cleaned_and_non_strings_and_empty_ones_dropped()
    {
        McpClientTokenScopes.Read(With(JsonNode.Parse("{\"scopes\":[\"wo\\u0007rk\", 3, \"\", \"  \", \"all\\u200b\", {\"a\":1}]}")!))
            .ShouldBe(["work", "all"]);
    }

    [Test]
    public void Storing_keeps_as_many_entries_as_fit_the_column_and_reading_back_gives_them()
    {
        var many = Enumerable.Range(0, 30).Select(index => $"scope-{index:D2}").ToList();

        var stored = McpClientTokenScopes.Serialize(many)!;

        stored.Length.ShouldBeLessThanOrEqualTo(McpClientFieldLimits.ScopesLength);
        var back = McpClientTokenScopes.Parse(stored)!;
        back.Count.ShouldBeGreaterThan(0);
        back.ShouldBe(many.Take(back.Count));
        McpClientTokenScopes.Serialize(null).ShouldBeNull();
        McpClientTokenScopes.Serialize([]).ShouldBe("[]");
        McpClientTokenScopes.Parse("[]").ShouldBe([]);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("work")]
    [TestCase("{\"a\":1}")]
    [TestCase("[1,2]")]
    public void A_stored_value_that_is_no_list_of_strings_reads_as_not_reported(string? stored) =>
        McpClientTokenScopes.Parse(stored).ShouldBeNull();

    private static ServerCapabilities With(object value, string key = McpTokenScopeCapability.Key) =>
        new() { Experimental = new Dictionary<string, object> { [key] = value } };
}
