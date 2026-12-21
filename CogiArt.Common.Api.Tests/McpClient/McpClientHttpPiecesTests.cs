// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.McpClient.Remote;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The HTTP pieces the McpClient area builds on: the primary handler keeps no cookies, follows no redirect and uses no proxy; the
/// over-cap exception is neither an <see cref="IOException"/> nor an <see cref="HttpRequestException"/> (the SDK treats those two as a
/// network error while reading a stream and would resume with a new request); the deadline cancels after its seconds.
/// </summary>
[TestFixture]
public class McpClientHttpPiecesTests
{
    [Test]
    public void The_primary_handler_keeps_no_cookies_follows_no_redirect_and_uses_no_proxy()
    {
        using var handler = McpClientHttpClientSetup.PrimaryHandler();

        handler.UseCookies.ShouldBeFalse();
        handler.AllowAutoRedirect.ShouldBeFalse();
        handler.UseProxy.ShouldBeFalse();
        handler.PooledConnectionLifetime.ShouldBe(TimeSpan.FromMinutes(McpClientHttpClientSetup.PooledConnectionMinutes));
    }

    [Test]
    public void The_over_cap_exception_is_no_network_error_for_the_sdk()
    {
        var exception = new LlmResponseTooLargeException();

        exception.ShouldNotBeAssignableTo<IOException>();
        exception.ShouldNotBeAssignableTo<HttpRequestException>();
    }

    [Test]
    public async Task The_deadline_cancels_after_its_seconds_and_follows_the_caller()
    {
        using var caller = new CancellationTokenSource();
        using var deadline = McpClientCallDeadline.Start(1, caller.Token);

        deadline.IsCancellationRequested.ShouldBeFalse();
        await Task.Delay(TimeSpan.FromMilliseconds(1500));
        deadline.IsCancellationRequested.ShouldBeTrue();

        using var second = McpClientCallDeadline.Start(60, caller.Token);
        await caller.CancelAsync();
        second.IsCancellationRequested.ShouldBeTrue();
    }
}
