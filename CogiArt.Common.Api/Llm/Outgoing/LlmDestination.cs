// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Outgoing;

/// <summary>Where the content of the default model or of a task goes.</summary>
/// <param name="IsLocal">True for a model on this machine or network</param>
/// <param name="IsShared">True for a model of the linked source</param>
internal sealed record LlmDestination(bool IsLocal, bool IsShared);
