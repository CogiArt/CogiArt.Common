// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

[TestFixture]
public class SignInLimitsTests
{
    private static readonly DateTime Since = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    public void The_limits_are_those_of_the_design()
    {
        SignInLimits.AttemptLifetime.ShouldBe(TimeSpan.FromMinutes(5));
        SignInLimits.ApprovalLifetime.ShouldBe(TimeSpan.FromSeconds(60));
        SignInLimits.StatusInterval.ShouldBe(TimeSpan.FromSeconds(60));
        SignInLimits.OfflineGrace.ShouldBe(TimeSpan.FromHours(48));
        SignInLimits.MaxOpenAttempts.ShouldBeGreaterThan(1);
    }

    [TestCase(0, true)]
    [TestCase(59, true)]
    [TestCase(60, false)]
    [TestCase(61, false)]
    [TestCase(-1, false)]
    public void A_time_window_is_open_only_before_its_end_and_never_before_its_start(int secondsLater, bool expected) =>
        SignInLimits.IsWithin(Since, Since.AddSeconds(secondsLater), SignInLimits.ApprovalLifetime).ShouldBe(expected);
}
