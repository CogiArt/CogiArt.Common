// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Settings;

public enum UpdateLlmProviderResult
{
    Updated = 0,
    UnknownProvider = 1,
    InvalidBaseUrl = 2,
    InvalidProviderName = 3,
    ManagedElsewhere,
    Conflict,
}
