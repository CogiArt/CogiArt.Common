// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Settings;

public enum DeleteLlmProviderResult
{
    Deleted = 0,
    UnknownProvider = 1,
    HoldsDefaultModel = 2,
    ManagedElsewhere,
}