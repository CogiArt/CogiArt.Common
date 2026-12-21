// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Endpoints;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>The route inputs that carry a token never print it (a record's generated ToString would).</summary>
[TestFixture]
public class McpClientInputRecordsTests
{
    private const string Token = "token_must_not_print_9876";

    [Test]
    public void No_input_prints_its_token()
    {
        new McpClientConnectionInput("peer", "Peer", "http://127.0.0.1:5100/mcp", Token).ToString().ShouldNotContain(Token);
        new McpClientEndpointInput("http://127.0.0.1:5100/mcp", Token).ToString().ShouldNotContain(Token);
        new McpClientTokenInput(Token).ToString().ShouldNotContain(Token);
    }
}
