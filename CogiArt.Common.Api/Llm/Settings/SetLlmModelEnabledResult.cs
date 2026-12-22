// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Settings;

public enum SetLlmModelEnabledResult
{
    Done = 0,
    UnknownModel = 1,
    IsDefault = 2,
    ManagedElsewhere,
}
