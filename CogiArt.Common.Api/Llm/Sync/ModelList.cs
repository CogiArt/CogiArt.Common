// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Sync;

/// <summary>
/// The answer to a model list request.
/// </summary>
/// <param name="Outcome">Whether the list was read, and why not</param>
/// <param name="Models">The listed models; empty unless <see cref="ModelListOutcome.Listed"/></param>
/// <param name="Incomplete">True when the provider signalled that more pages follow, so the list does not hold every model</param>
public sealed record ModelList(ModelListOutcome Outcome, IReadOnlyList<DiscoveredModel> Models, bool Incomplete = false);
