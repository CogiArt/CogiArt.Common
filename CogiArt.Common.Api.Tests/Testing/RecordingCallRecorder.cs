// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Usage;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>Keeps every counted call.</summary>
internal sealed class RecordingCallRecorder : ILlmCallRecorder
{
    internal List<LlmCallRecord> Calls { get; } = [];

    public Task RecordAsync(LlmCallRecord call)
    {
        Calls.Add(call);
        return Task.CompletedTask;
    }
}
