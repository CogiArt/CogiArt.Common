// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient;

/// <summary>
/// The column lengths of the McpClient tables and the size of an owner request body.
/// </summary>
public static class McpClientFieldLimits
{
    public const int KeyLength = 12;
    public const int NameLength = 60;
    public const int BaseUrlLength = 400;
    public const int DisplaySuffixLength = 4;
    public const int ServerNameLength = 100;
    public const int ServerVersionLength = 50;
    public const int ProtocolVersionLength = 20;
    public const int ScopesLength = 200;
    public const int ToolNameLength = 128;
    public const int ToolTitleLength = 200;
    public const int ToolDescriptionLength = 10_000;
    public const int HashLength = 64;
    public const int MaxTokenLength = 4096;
    public const int MaxBodyBytes = 16 * 1024;
}
