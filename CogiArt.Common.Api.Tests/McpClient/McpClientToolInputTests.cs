// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Tools;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>Which input schemas say for certain that a tool takes nothing; anything else counts as taking input.</summary>
[TestFixture]
public class McpClientToolInputTests
{
    [TestCase("""{"type":"object","properties":{},"additionalProperties":false}""")]
    [TestCase("""{"type": "object", "properties": {}, "additionalProperties": false}""")]
    [TestCase("""{"additionalProperties":false,"type":"object"}""")]
    [TestCase("""{"type":"object","required":[],"additionalProperties":false}""")]
    public void A_closed_schema_without_properties_takes_nothing(string schema) => McpClientToolInput.TakesNone(schema).ShouldBeTrue();

    [TestCase(null)]
    [TestCase("")]
    [TestCase("no json")]
    [TestCase("[]")]
    [TestCase("null")]
    [TestCase("{}")]
    [TestCase("""{"type":"object"}""")]
    [TestCase("""{"type":"object","properties":{}}""")]
    [TestCase("""{"type":"object","properties":{},"additionalProperties":true}""")]
    [TestCase("""{"type":"object","properties":{},"additionalProperties":{"type":"string"}}""")]
    [TestCase("""{"type":"object","properties":{"a":{"type":"string"}},"additionalProperties":false}""")]
    [TestCase("""{"type":"object","properties":[],"additionalProperties":false}""")]
    [TestCase("""{"type":["object","string"],"additionalProperties":false}""")]
    [TestCase("""{"type":"string","additionalProperties":false}""")]
    [TestCase("""{"type":"object","patternProperties":{".*":{}},"additionalProperties":false}""")]
    [TestCase("""{"type":"object","required":["a"],"additionalProperties":false}""")]
    [TestCase("""{"type":"object","additionalProperties":true,"additionalProperties":false}""")]
    public void Every_other_schema_counts_as_taking_input(string? schema) => McpClientToolInput.TakesNone(schema).ShouldBeFalse();
}
