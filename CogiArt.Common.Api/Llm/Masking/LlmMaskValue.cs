// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>One value of the app that is replaced before a text goes to a cloud model. Its string form names the kind only.</summary>
/// <param name="Kind">What the value is; a name is also found by its single words, in another spelling of its accents and with a genitive s</param>
/// <param name="Value">The value as the app knows it</param>
/// <param name="WholeOnly">Counts only as it is written, never by its single words: for a company or a name of everyday words</param>
public sealed record LlmMaskValue(LlmMaskKind Kind, string Value, bool WholeOnly = false)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Kind)).Append(" = ").Append(Kind);
        return true;
    }
}
