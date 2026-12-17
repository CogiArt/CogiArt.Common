// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Llm.Settings;

public enum AddLlmModelResult
{
    Added = 0,
    UnknownProvider = 1,
    DuplicateModelId = 2,
}
