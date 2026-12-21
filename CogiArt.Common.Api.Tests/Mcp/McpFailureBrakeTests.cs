// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Auth;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// The brake's bookkeeping: a full window is never evicted (rotating addresses cannot reset it), only ended or below-limit windows make
/// room; with nothing to evict a new key is not tracked and its malformed tokens are refused; the eviction is cheap for a large tracker;
/// failed lookups of well-formed tokens have their own, higher global ceiling.
/// </summary>
[TestFixture]
public class McpFailureBrakeTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public void Rotating_addresses_cannot_evict_a_full_window()
    {
        var (brake, _) = Create(limits =>
        {
            limits.FailedSignInsPerAddress = 2;
            limits.MaxTrackedAddresses = 2;
        });
        brake.RegisterFailure("attacker", wellFormed: false);
        brake.RegisterFailure("attacker", wellFormed: false);

        for (var rotation = 0; rotation < 1000; rotation++)
        {
            brake.RegisterFailure($"rotating-{rotation}", wellFormed: false);
        }

        brake.IsBlocked("attacker").ShouldBeTrue();
    }

    [Test]
    public void An_ended_full_window_makes_room()
    {
        var (brake, time) = Create(limits =>
        {
            limits.FailedSignInsPerAddress = 1;
            limits.MaxTrackedAddresses = 1;
        });
        brake.RegisterFailure("first", wellFormed: false);
        brake.RefusesMalformed("second").ShouldBeTrue();

        time.Advance(TimeSpan.FromSeconds(60));
        brake.RegisterFailure("second", wellFormed: false);

        brake.IsBlocked("second").ShouldBeTrue();
        brake.IsBlocked("first").ShouldBeFalse();
    }

    [Test]
    public void With_only_full_windows_a_new_key_is_not_tracked_and_its_malformed_tokens_are_refused()
    {
        var (brake, _) = Create(limits =>
        {
            limits.FailedSignInsPerAddress = 1;
            limits.MaxTrackedAddresses = 2;
        });
        brake.RegisterFailure("a", wellFormed: false);
        brake.RegisterFailure("b", wellFormed: false);

        brake.RegisterFailure("c", wellFormed: false);

        brake.IsBlocked("a").ShouldBeTrue();
        brake.IsBlocked("b").ShouldBeTrue();
        brake.IsBlocked("c").ShouldBeFalse();
        brake.RefusesMalformed("c").ShouldBeTrue();
    }

    [Test]
    public void A_below_limit_window_is_evicted_oldest_first()
    {
        var (brake, time) = Create(limits =>
        {
            limits.FailedSignInsPerAddress = 2;
            limits.MaxTrackedAddresses = 2;
        });
        brake.RegisterFailure("old", wellFormed: false);
        time.Advance(TimeSpan.FromSeconds(1));
        brake.RegisterFailure("young", wellFormed: false);
        time.Advance(TimeSpan.FromSeconds(1));

        brake.RegisterFailure("new", wellFormed: false);
        brake.RegisterFailure("young", wellFormed: false);
        brake.RegisterFailure("old", wellFormed: false);

        brake.IsBlocked("young").ShouldBeTrue();
        brake.IsBlocked("old").ShouldBeFalse();
    }

    [Test]
    public void A_large_tracker_evicts_without_scanning()
    {
        var (brake, _) = Create(limits =>
        {
            limits.FailedSignInsPerAddress = 3;
            limits.FailedSignInsGlobal = int.MaxValue;
            limits.MaxTrackedAddresses = 100_000;
        });
        var watch = Stopwatch.StartNew();

        for (var key = 0; key < 300_000; key++)
        {
            brake.RegisterFailure($"k{key}", wellFormed: false);
        }

        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(3));
    }

    [Test]
    public void Failed_lookups_have_their_own_higher_ceiling()
    {
        var (brake, _) = Create(limits =>
        {
            limits.FailedSignInsGlobal = 2;
            limits.FailedLookupsGlobal = 5;
        });
        for (var key = 0; key < 5; key++)
        {
            brake.RegisterFailure($"k{key}", wellFormed: true);
        }

        brake.LookupCeilingReached().ShouldBeTrue();
        brake.RefusesMalformed("fresh").ShouldBeFalse();
    }

    [Test]
    public void The_lookup_ceiling_defaults_to_ten_times_the_malformed_limit() =>
        new KcMcpLimits().FailedLookupsGlobal.ShouldBe(10 * new KcMcpLimits().FailedSignInsGlobal);

    private static (McpFailureBrake Brake, ManualTimeProvider Time) Create(Action<KcMcpLimits> configure)
    {
        var options = new CogiArtCommonOptions();
        configure(options.Mcp.Limits);
        var time = new ManualTimeProvider(Start);
        return (new McpFailureBrake(Options.Create(options), time, NullLogger<McpFailureBrake>.Instance), time);
    }
}
