// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.McpClient.Remote;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.McpClient.Tools;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// The services of the request a run handle belongs to.
/// </summary>
internal sealed record McpClientRunContext(
    IMcpClientRepository Repository, McpClientTokenProtector Protector, RemoteMcpServerClient Remote, McpClientAuditHmac Hmac,
    IOptions<CogiArtCommonOptions> Options, TimeProvider Time, McpClientToolService Tools,
    McpClientTokenRenewalService Renewals, IMcpClientResultFramer Framer, ILogger Logger);
