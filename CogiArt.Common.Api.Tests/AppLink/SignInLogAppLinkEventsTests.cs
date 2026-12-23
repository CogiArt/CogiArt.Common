// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

[TestFixture]
[NonParallelizable]
public class SignInLogAppLinkEventsTests
{
    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_connecting_app_is_written_to_the_sign_in_log_without_its_name()
    {
        await using var context = new AuthOnlyTestDbContext(
            new DbContextOptionsBuilder<AuthOnlyTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);
        var events = new SignInLogAppLinkEvents(new SignInEventRecorder(
            new SignInEventRepository<AuthOnlyTestDbContext>(context), TimeProvider.System,
            NullLogger<SignInEventRecorder>.Instance));
        var request = new DefaultHttpContext();
        request.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.9");

        await events.ConnectedAsync(Guid.NewGuid(), "Some app", request, CancellationToken.None);

        var row = await context.Set<SignInEvent>().SingleAsync();
        (row.Kind, row.Outcome, row.Method, row.Ip, row.SessionId)
            .ShouldBe((SignInEventKind.AppConnected, SignInEventOutcome.Succeeded, null, "203.0.113.9", null));
    }
}
