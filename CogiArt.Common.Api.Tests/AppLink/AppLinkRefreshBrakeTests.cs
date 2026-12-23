// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Tests.Testing;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

[TestFixture]
public class AppLinkRefreshBrakeTests
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(AppLinkLimits.RefreshBrakeSeconds);

    private readonly SettableClockTimeProvider _time = new(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));

    [Test]
    public void A_second_question_waits_for_the_pause()
    {
        var brake = new AppLinkRefreshBrake(_time);

        brake.TryPass().ShouldBeTrue();
        brake.TryPass().ShouldBeFalse();
        _time.Pass(Pause);
        brake.TryPass().ShouldBeTrue();
    }

    [Test]
    public void A_clock_set_back_does_not_hold_the_next_question()
    {
        var brake = new AppLinkRefreshBrake(_time);
        brake.TryPass().ShouldBeTrue();

        _time.Wall -= TimeSpan.FromDays(1);
        _time.Pass(Pause);

        brake.TryPass().ShouldBeTrue();
    }
}
