// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <param name="ProviderId">The provider</param>
/// <param name="Confirmed">The origin the owner last saw; empty for a provider a check added</param>
public sealed record LlmRestingOrigin(string ProviderId, string Confirmed);
