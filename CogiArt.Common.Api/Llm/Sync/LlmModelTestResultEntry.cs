// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Sync;

public sealed record LlmModelTestResultEntry(string ApiModelId, string ModelName, bool Passed, ModelTestErrorKind? ErrorKind, int DurationMs);
