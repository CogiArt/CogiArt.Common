// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn.Emergency;

/// <summary>
/// The statements the server README gives root for the case that no release can end the emergency links, run as written against the
/// real tables: an emergency command nobody ran is first tried when it is needed.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class EmergencyHandWayTests
{
    private const string ReadmeFile = "deploy/server/README.md";

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task The_statements_of_the_README_end_the_session_and_the_open_link()
    {
        await using var app = await EmergencyLinkTestApp.StartAsync();
        var cookie = await app.UseAsync(await app.CreateAsync());
        var open = await app.CreateAsync();
        var statements = Statements();

        await app.WithAsync(services =>
            services.GetRequiredService<SignInLinkedTestDbContext>().Database.ExecuteSqlRawAsync(statements));

        (await app.IsSignedInAsync(cookie)).ShouldBeFalse();
        (await app.ActiveAsync(OwnerAuthMethod.EmergencyLink)).ShouldBeEmpty();
        (await app.LinksAsync()).ShouldAllBe(link => link.InvalidatedUtc != null);
        (await app.StatusOfAsync(open)).ShouldBe(System.Net.HttpStatusCode.Conflict);
    }

    // The block in psql's -c '...' that begins the transaction; the README indents it inside a list.
    private static string Statements()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, ReadmeFile)))
        {
            folder = folder.Parent;
        }

        folder.ShouldNotBeNull();
        var found = Regex.Match(File.ReadAllText(Path.Combine(folder.FullName, ReadmeFile)), "-c '(BEGIN;[^']*emergency_link[^']*COMMIT;)'");
        found.Success.ShouldBeTrue("the README no longer holds the statements of the way by hand");
        return found.Groups[1].Value;
    }
}
