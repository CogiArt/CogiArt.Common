// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Tokens;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Mcp.Auth;

/// <summary>
/// The failure brake of the MCP token sign-in (<see cref="KcBearerFailureBrake"/>) with the MCP limits (<see cref="KcMcpLimits"/>:
/// failures per client key of <see cref="McpClientAddress"/>, malformed tokens and failed lookups over all clients, per window). A
/// singleton; a restart clears it.
/// </summary>
/// <param name="options">The limits</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives one warning per filled global window, never an address or a token</param>
public sealed class McpFailureBrake(IOptions<CogiArtCommonOptions> options, TimeProvider time, ILogger<McpFailureBrake> logger)
    : KcBearerFailureBrake(() => LimitsOf(options.Value.Mcp.Limits), AreaName, time, logger)
{
    public const string AreaName = "MCP";

    private static KcBearerBrakeLimits LimitsOf(KcMcpLimits limits) =>
        new(limits.FailedSignInsPerAddress, limits.FailedSignInsGlobal, limits.FailedLookupsGlobal, limits.FailureWindowSeconds, limits.MaxTrackedAddresses);
}
