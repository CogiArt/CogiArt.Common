// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Discovery;

public enum ProviderConnectivity
{
    Unknown = 0,
    Reachable = 1,
    ReachableNeedsKey = 2,
    Unreachable = 3,
}
