// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Settings;

public enum SetDefaultLlmModelResult
{
    Done = 0,
    UnknownModel = 1,
    ProviderNotReady = 2,
    ManagedElsewhere = 3,
}
