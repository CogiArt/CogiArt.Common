// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Usage;

public interface ILlmCallRecorder
{
    /// <summary>
    /// Adds the call to the count of its day. It never throws and returns after a short time limit of its own at the latest; it takes
    /// no cancellation token, because a cancelled call counts too.
    /// </summary>
    /// <param name="call">The finished call</param>
    Task RecordAsync(LlmCallRecord call);
}
