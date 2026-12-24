// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>Why a call waits for the owner.</summary>
public enum McpClientConfirmReason
{
    /// <summary>The tool is set to ask before every call.</summary>
    ToolPolicy,

    /// <summary>The conversation holds content that is not the owner's own words and the connection can pass content outside.</summary>
    ForeignContentOutward,
}
