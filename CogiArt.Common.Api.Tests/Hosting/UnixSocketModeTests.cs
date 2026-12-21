// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The Unix socket rules of the server mode, fail closed, on a Linux-like fake file system (so they run on Windows): the socket folder
/// must exist and give other users no access before the start; after binding the socket must take the mode 0660 and keep it, otherwise
/// the host stops; until that check is done every request is answered 503.
/// </summary>
[TestFixture]
public class UnixSocketModeTests
{
    private const string Folder = "/run/app";
    private const string Socket = "/run/app/api.sock";
    private const UnixFileMode Folder0750 =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute;
    private const UnixFileMode Socket0777 = (UnixFileMode)0b111_111_111;

    [Test]
    public async Task A_socket_folder_open_to_other_users_stops_the_start()
    {
        var files = new FakeUnixFileSystem();
        files.Modes[Folder] = Folder0750 | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;

        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(files));

        failure.Message.ShouldContain(string.Format(KcUnixSocketCheck.SocketFolderOpenProblemFormat, Socket));
        files.SetCalls.ShouldBeEmpty();
    }

    [Test]
    public async Task A_socket_folder_the_group_may_write_stops_the_start()
    {
        var files = new FakeUnixFileSystem();
        files.Modes[Folder] = Folder0750 | UnixFileMode.GroupWrite;

        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(files));

        failure.Message.ShouldContain(string.Format(KcUnixSocketCheck.SocketFolderGroupWritableProblemFormat, Socket));
        files.SetCalls.ShouldBeEmpty();
    }

    [Test]
    public async Task A_setgid_socket_folder_starts()
    {
        var files = new FakeUnixFileSystem();
        files.Modes[Folder] = Folder0750 | UnixFileMode.SetGroup;

        await using var host = await StartAsync(files);
    }

    [Test]
    public async Task A_missing_socket_folder_stops_the_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(new FakeUnixFileSystem()));

        failure.Message.ShouldContain(string.Format(KcUnixSocketCheck.SocketFolderMissingProblemFormat, Socket));
    }

    [Test]
    public async Task A_failed_mode_change_stops_the_host()
    {
        var files = ClosedFolder();
        files.FailSetMode = true;

        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(files));

        failure.Message.ShouldContain(string.Format(KcUnixSocketCheck.SocketModeProblemFormat, Socket));
    }

    [Test]
    public async Task A_socket_that_keeps_another_mode_stops_the_host()
    {
        var files = ClosedFolder();
        files.Modes[Socket] = Socket0777;
        files.IgnoreSetMode = true;

        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(files));

        failure.Message.ShouldContain(string.Format(KcUnixSocketCheck.SocketModeProblemFormat, Socket));
    }

    [Test]
    public async Task A_closed_folder_and_a_socket_set_to_0660_start_and_no_request_is_served_before()
    {
        var files = ClosedFolder();
        files.Modes[Socket] = Socket0777;
        files.ReleaseSetMode = new ManualResetEventSlim();
        WebApplication? started = null;
        var starting = Task.Run(() => StartAsync(files, app => started = app));
        files.SetModeEntered.Wait(TimeSpan.FromSeconds(30)).ShouldBeTrue();

        var early = await PublicClient(started!).GetAsync("/echo");
        files.ReleaseSetMode.Set();
        await using var host = await starting;

        early.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        files.SetCalls.ShouldBe([(Socket, KcHostingDefaults.UnixSocketFileMode)]);
        (await PublicClient(host.App).GetAsync("/echo")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static HttpClient PublicClient(WebApplication app)
    {
        var client = app.GetTestClient();
        client.BaseAddress = new Uri($"http://{ServerModeHost.PublicHost}/");
        return client;
    }
    private static FakeUnixFileSystem ClosedFolder()
    {
        var files = new FakeUnixFileSystem();
        files.Modes[Folder] = Folder0750;
        return files;
    }

    private static Task<ServerModeHost> StartAsync(FakeUnixFileSystem files, Action<WebApplication>? beforeStart = null) =>
        ServerModeHost.StartAsync(
            map: app => app.MapGet("/echo", () => "ok"),
            configuration: new() { ["urls"] = "http://unix:" + Socket },
            services: services => services.AddSingleton<IKcUnixFileSystem>(files),
            beforeStart: beforeStart);
}
