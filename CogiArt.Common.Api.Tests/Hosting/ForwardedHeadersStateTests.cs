// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The leftover flag decays: it is set by a leftover, stays set while leftovers keep coming, and clears after a quiet period of
/// <see cref="KcHostingDefaults.ForwardedHeadersLeftoverQuietPeriod"/> without one (the health check turns healthy again); a new episode
/// after a quiet period writes the warning once more.
/// </summary>
[TestFixture]
public class ForwardedHeadersStateTests
{
    [Test]
    public async Task The_leftover_flag_clears_after_a_quiet_period_and_a_new_episode_warns_again()
    {
        var time = new ManualTimeProvider(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero));
        var logs = new LogCapture();
        using var loggers = LoggerFactory.Create(builder => builder.AddProvider(new CapturingLoggerProvider(logs)));
        var state = new KcForwardedHeadersState(loggers, time);
        var health = new KcForwardedHeadersHealthCheck(state);
        var quiet = KcHostingDefaults.ForwardedHeadersLeftoverQuietPeriod;

        state.Report();
        time.Advance(quiet / 2);
        state.Report();
        time.Advance(quiet - TimeSpan.FromSeconds(1));
        state.UnprocessedForwardedHeadersSeen.ShouldBeTrue();
        (await health.CheckHealthAsync(new HealthCheckContext())).Status.ShouldBe(HealthStatus.Degraded);

        time.Advance(TimeSpan.FromSeconds(1));
        state.UnprocessedForwardedHeadersSeen.ShouldBeFalse();
        (await health.CheckHealthAsync(new HealthCheckContext())).Status.ShouldBe(HealthStatus.Healthy);
        logs.Messages.Count(message => message == KcForwardedHeadersState.LeftoverWarning).ShouldBe(1);

        state.Report();
        state.UnprocessedForwardedHeadersSeen.ShouldBeTrue();
        logs.Messages.Count(message => message == KcForwardedHeadersState.LeftoverWarning).ShouldBe(2);
    }
}
