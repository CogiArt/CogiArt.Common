// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Sync;

public sealed record ProviderSyncSummary(
    string ProviderId,
    int NewModelsCount,
    int FailedModelsCount,
    int DeactivatedModelsCount,
    ProviderSyncSkip? Skipped,
    bool ListIncomplete = false);
