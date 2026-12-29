// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using NUnit.Framework;
using Shouldly;

namespace CogiArt.Common.Api.Tests;

[TestFixture]
public class KcConversationRetentionTests
{
    private static readonly DateTime Now = new(2027, 1, 2, 12, 0, 0, DateTimeKind.Utc);

    [TestCase(5, false)]
    [TestCase(91, false)]
    [TestCase(92, true)]
    public void A_conversation_is_gone_92_days_after_its_last_message(int age, bool gone) =>
        (Now.AddDays(-age) <= KcConversationRetention.ExpiredAtOrBefore(Now)).ShouldBe(gone);
}
