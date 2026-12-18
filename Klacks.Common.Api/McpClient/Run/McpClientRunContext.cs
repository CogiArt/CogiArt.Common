// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Common.Api.McpClient.Remote;
using Klacks.Common.Api.McpClient.Service;
using Klacks.Common.Api.McpClient.Store;
using Klacks.Common.Api.McpClient.Tools;
using Microsoft.Extensions.Options;

namespace Klacks.Common.Api.McpClient.Run;

/// <summary>
/// The services of the request a run handle belongs to.
/// </summary>
internal sealed record McpClientRunContext(
    IMcpClientRepository Repository, McpClientTokenProtector Protector, RemoteMcpServerClient Remote, McpClientAuditHmac Hmac,
    IOptions<KlacksCommonOptions> Options, TimeProvider Time, McpClientToolService Tools);
