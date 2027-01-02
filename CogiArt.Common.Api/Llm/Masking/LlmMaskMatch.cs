// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>A value found in a text and where it stands. It holds no text itself, so it never prints a value.</summary>
/// <param name="Kind">What the value is</param>
/// <param name="Index">Start of the value</param>
/// <param name="Length">Length of the value</param>
internal readonly record struct LlmMaskMatch(LlmMaskKind Kind, int Index, int Length);
