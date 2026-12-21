// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Sync;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// Only one model update (or web discovery) holds the gate at a time; the lease frees it once, also when disposed twice.
/// </summary>
[TestFixture]
public class LlmModelSyncGateTests
{
    [Test]
    public void A_second_entry_is_refused_until_the_first_lease_is_disposed()
    {
        var gate = new LlmModelSyncGate();

        var first = gate.TryEnter().ShouldNotBeNull();
        gate.TryEnter().ShouldBeNull();
        first.Dispose();
        first.Dispose();

        var second = gate.TryEnter().ShouldNotBeNull();
        gate.TryEnter().ShouldBeNull();
        second.Dispose();
    }
}