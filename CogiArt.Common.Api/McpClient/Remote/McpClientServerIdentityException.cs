// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Remote;

/// <summary>
/// Thrown inside a call after initialize when the server is not the expected one (another or no name) or runs another version; it ends
/// the operation before tools/call and becomes <see cref="Failure"/>.
/// </summary>
/// <param name="failure">ServerChanged or VersionChanged</param>
internal sealed class McpClientServerIdentityException(McpClientRemoteFailure failure) : Exception(failure.ToString())
{
    public McpClientRemoteFailure Failure { get; } = failure;
}
