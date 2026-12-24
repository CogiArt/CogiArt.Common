// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// One step of a command on the token of another app, in <c>mcp_app_token_event</c>: when, which app, which token, what. Written in the
/// transaction of the step itself and never with a secret, a hash or a suffix.
/// </summary>
public class McpAppTokenEvent
{
    public long Id { get; set; }

    public DateTime OccurredUtc { get; set; }

    [MaxLength(McpFieldLimits.IssuedForLength)]
    public string App { get; set; } = string.Empty;

    public Guid TokenId { get; set; }

    public McpAppTokenEventKind Kind { get; set; }

    public override string ToString() => nameof(McpAppTokenEvent);
}
