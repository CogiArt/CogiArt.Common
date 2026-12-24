// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.McpClient.Endpoints;
using CogiArt.Common.Api.McpClient.Service;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>A refused end of a token is answered under its own field, not as a refused token.</summary>
[TestFixture]
public class McpClientRefusalTests
{
    [TestCase(McpClientConnectionOutcome.InvalidTokenExpiry, McpClientEndpointTexts.TokenExpiresUtcKey)]
    [TestCase(McpClientConnectionOutcome.InvalidToken, McpClientEndpointTexts.TokenKey)]
    public void A_refusal_names_its_field(McpClientConnectionOutcome outcome, string field)
    {
        var result = McpClientEndpoints.Refusal(outcome);

        result.ShouldBeAssignableTo<IStatusCodeHttpResult>()!.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        var body = JsonSerializer.SerializeToElement(result.ShouldBeAssignableTo<IValueHttpResult>()!.Value);
        body.GetProperty("errors").EnumerateObject().ShouldHaveSingleItem().Name.ShouldBe(field);
    }
}
