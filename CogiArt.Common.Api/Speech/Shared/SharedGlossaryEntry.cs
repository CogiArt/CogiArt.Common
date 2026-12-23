// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Shared;

/// <summary>One name of the source's own name list.</summary>
public sealed record SharedGlossaryEntry(string Term, IReadOnlyList<string> Mishearings);
