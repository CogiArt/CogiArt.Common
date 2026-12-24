// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using CogiArt.Common.Api.Core.Notices;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Notices;

/// <summary>An app that takes a notice slowly, or with unsaved work of its own, holds up and disturbs nothing.</summary>
[TestFixture]
public sealed class OwnerSecurityNotifierTests
{
    [Test]
    public async Task The_app_takes_a_notice_in_a_scope_of_its_own()
    {
        IServiceProvider? taking = null;
        var notices = Substitute.For<IOwnerSecurityNotices>();
        await using var services = Services(provider =>
        {
            taking = provider;
            return notices;
        });
        await using var asking = services.CreateAsyncScope();

        await asking.ServiceProvider.GetRequiredService<OwnerSecurityNotifier>().TellAsync(Guid.NewGuid(), OwnerSecurityNoticeKind.AppConnected, "App");

        await notices.Received(1).NoticeAsync(Arg.Any<Guid>(), OwnerSecurityNoticeKind.AppConnected, "App", Arg.Any<DateTime>());
        taking.ShouldNotBeNull().ShouldNotBeSameAs(asking.ServiceProvider);
        Should.Throw<ObjectDisposedException>(() => taking.GetService(typeof(TimeProvider)));
    }

    [Test]
    [CancelAfter(30_000)]
    public async Task An_app_that_never_returns_is_left_after_a_short_time(CancellationToken cancellationToken)
    {
        var notices = Substitute.For<IOwnerSecurityNotices>();
        notices.NoticeAsync(default, default, default!, default).ReturnsForAnyArgs(new TaskCompletionSource().Task);
        await using var services = Services(_ => notices);
        await using var asking = services.CreateAsyncScope();
        var watch = Stopwatch.StartNew();

        await asking.ServiceProvider.GetRequiredService<OwnerSecurityNotifier>()
            .TellAsync(Guid.NewGuid(), OwnerSecurityNoticeKind.AppConnected, "App").WaitAsync(cancellationToken);

        watch.Elapsed.ShouldBeInRange(TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(20));
    }

    [Test]
    [CancelAfter(30_000)]
    public async Task A_notice_counts_as_taken_only_when_the_app_returned_in_time(CancellationToken cancellationToken)
    {
        var notices = Substitute.For<IOwnerSecurityNotices>();
        await using var services = Services(_ => notices);
        await using var asking = services.CreateAsyncScope();
        var notifier = asking.ServiceProvider.GetRequiredService<OwnerSecurityNotifier>();
        var happened = new DateTime(2026, 12, 24, 8, 0, 0, DateTimeKind.Utc);

        (await notifier.TellAsync(Guid.NewGuid(), OwnerSecurityNoticeKind.HouseUnreachable, "House", happened)).ShouldBeTrue();
        await notices.Received(1).NoticeAsync(Arg.Any<Guid>(), OwnerSecurityNoticeKind.HouseUnreachable, "House", happened);

        notices.NoticeAsync(default, default, default!, default).ReturnsForAnyArgs(Task.FromException(new IOException("full")));
        (await notifier.TellAsync(Guid.NewGuid(), OwnerSecurityNoticeKind.HouseUnreachable, "House")).ShouldBeFalse();
        notices.NoticeAsync(default, default, default!, default).ReturnsForAnyArgs(new TaskCompletionSource().Task);
        (await notifier.TellAsync(Guid.NewGuid(), OwnerSecurityNoticeKind.HouseUnreachable, "House").WaitAsync(cancellationToken)).ShouldBeFalse();

        await using var without = new ServiceCollection().AddLogging().AddSingleton(TimeProvider.System).AddScoped<OwnerSecurityNotifier>()
            .BuildServiceProvider();
        await using var scope = without.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<OwnerSecurityNotifier>()
            .TellAsync(Guid.NewGuid(), OwnerSecurityNoticeKind.HouseUnreachable, "House")).ShouldBeFalse();
    }

    [Test]
    [CancelAfter(60_000)]
    public async Task Several_notices_share_one_time_limit(CancellationToken cancellationToken)
    {
        var notices = Substitute.For<IOwnerSecurityNotices>();
        notices.NoticeAsync(default, default, default!, default).ReturnsForAnyArgs(new TaskCompletionSource().Task);
        await using var services = Services(_ => notices);
        await using var asking = services.CreateAsyncScope();
        var watch = Stopwatch.StartNew();

        await asking.ServiceProvider.GetRequiredService<OwnerSecurityNotifier>()
            .TellEachAsync(OwnerSecurityNoticeKind.AiAddressChanged, ["One", "Two", "Three"]).WaitAsync(cancellationToken);

        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(9));
    }

    [Test]
    public async Task One_notice_the_app_refuses_does_not_keep_the_next_from_it()
    {
        var notices = Substitute.For<IOwnerSecurityNotices>();
        notices.NoticeAsync(default, default, "One", default).ReturnsForAnyArgs(
            call => call.Arg<string>() == "One" ? Task.FromException(new IOException("full")) : Task.CompletedTask);
        await using var services = Services(_ => notices);
        await using var asking = services.CreateAsyncScope();

        await asking.ServiceProvider.GetRequiredService<OwnerSecurityNotifier>()
            .TellEachAsync(OwnerSecurityNoticeKind.AiAddressChanged, ["One", "Two"]);

        await notices.Received(1).NoticeAsync(Arg.Any<Guid>(), OwnerSecurityNoticeKind.AiAddressChanged, "Two", Arg.Any<DateTime>());
    }

    private static ServiceProvider Services(Func<IServiceProvider, IOwnerSecurityNotices> notices) =>
        new ServiceCollection().AddLogging().AddSingleton(TimeProvider.System).AddScoped<OwnerSecurityNotifier>().AddScoped(notices)
            .BuildServiceProvider(validateScopes: true);
}
