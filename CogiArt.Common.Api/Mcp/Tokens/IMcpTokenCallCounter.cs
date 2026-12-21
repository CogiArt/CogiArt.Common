// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// Optional: the app counts the MCP calls of its tokens itself (the library keeps no call log) and the token list shows each count of
/// the last <see cref="WindowDays"/> days. Register it (scoped) to switch the count on; without it the list and the card show none.
/// </summary>
public interface IMcpTokenCallCounter
{
    /// <summary>The days the count looks back, greater than zero; the card names them.</summary>
    int WindowDays { get; }

    /// <param name="tokenIds">The tokens of the list</param>
    /// <param name="cancellationToken">Ends the count early</param>
    /// <returns>The number of calls per token id in the window; a token without an entry counts zero</returns>
    Task<IReadOnlyDictionary<Guid, int>> CountAsync(IReadOnlyCollection<Guid> tokenIds, CancellationToken cancellationToken);
}
