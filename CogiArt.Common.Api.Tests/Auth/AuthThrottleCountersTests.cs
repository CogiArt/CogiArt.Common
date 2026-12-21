// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Throttle;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The keys of the brake counters keep the reference app's names: the password way counts on <c>pw:global</c> and <c>pw:ip:&lt;prefix&gt;</c>,
/// an IPv4 address in IPv6 form counts as IPv4, an IPv6 client by its /64 network, and an unknown or unreadable address in one shared
/// bucket, never in none. The whole password way escalates only in the server mode.
/// </summary>
[TestFixture]
public class AuthThrottleCountersTests
{
    [TestCase("203.0.113.7", "pw:ip:203.0.113.7")]
    [TestCase("::ffff:203.0.113.7", "pw:ip:203.0.113.7")]
    [TestCase("2001:db8:1:2:3:4:5:6", "pw:ip:2001:db8:1:2::/64")]
    [TestCase("2001:db8:1:2:ffff:ffff:ffff:ffff", "pw:ip:2001:db8:1:2::/64")]
    [TestCase(null, "pw:ip:unknown")]
    [TestCase("not an address", "pw:ip:unknown")]
    public void Address_keys(string? address, string key) => AuthThrottleCounters.AddressKey(address).ShouldBe(key);

    [Test]
    public void The_password_way_counts_on_the_whole_way_first_and_then_the_address()
    {
        var counters = AuthThrottleCounters.ForPassword("203.0.113.7", serverMode: true);

        counters.Select(counter => counter.Key).ShouldBe(["pw:global", "pw:ip:203.0.113.7"]);
        counters[0].Policy.Escalates.ShouldBeTrue();
        counters[0].Scope.ShouldBe(AuthThrottleScope.PasswordPath);
        counters[1].Scope.ShouldBe(AuthThrottleScope.Address);
        AuthThrottleCounters.ForPassword("203.0.113.7", serverMode: false)[0].Policy.Escalates.ShouldBeFalse();
    }

    [Test]
    public void Session_counters_name_the_session_without_dashes()
    {
        var session = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e");

        AuthThrottleCounters.ForPasswordChange(session).ShouldHaveSingleItem().Key.ShouldBe("pwchange:session:0f8fad5bd9cb469fa16570867728950e");
        AuthThrottleCounters.ForStepUp(session).ShouldHaveSingleItem().Key.ShouldBe("stepup:session:0f8fad5bd9cb469fa16570867728950e");
    }

    [Test]
    public void The_longest_window_is_a_day() => AuthThrottleCounters.LongestWindow.ShouldBe(TimeSpan.FromHours(24));
}