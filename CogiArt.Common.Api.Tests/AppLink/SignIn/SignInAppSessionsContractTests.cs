// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Linked;
using NUnit.Framework;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>The contract check accepts sessions that keep the rules and names the rule of those that do not.</summary>
[TestFixture]
public sealed class SignInAppSessionsContractTests
{
    [Test]
    public async Task Sessions_that_keep_the_rules_pass()
    {
        var app = new FakeAppSessions();

        await Should.NotThrowAsync(() => SignInAppSessionsContract.CheckAsync(app, app.Now));
    }

    private static readonly object[] Broken =
    [
        new object[] { (Action<FakeAppSessions>)(app => app.DerivedAreFresh = true), SignInAppSessionsContract.DerivedFresh },
        new object[] { (Action<FakeAppSessions>)(app => app.DisplacesOwn = true), SignInAppSessionsContract.OwnDisplaced },
        new object[] { (Action<FakeAppSessions>)(app => app.BrakesPerSession = true), SignInAppSessionsContract.NoSharedBrake },
        new object[] { (Action<FakeAppSessions>)(app => app.DerivedEndingEndsOwn = true), SignInAppSessionsContract.OwnEndedAsDerived },
    ];

    [TestCaseSource(nameof(Broken))]
    public async Task A_broken_rule_is_named(object broken, string rule)
    {
        var app = new FakeAppSessions();
        ((Action<FakeAppSessions>)broken)(app);

        var failure = await Should.ThrowAsync<InvalidOperationException>(() => SignInAppSessionsContract.CheckAsync(app, app.Now));

        failure.Message.ShouldBe(rule);
    }
}
