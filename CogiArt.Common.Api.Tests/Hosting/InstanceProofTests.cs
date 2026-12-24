// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>The identity ping a desktop shell asks before it trusts whoever holds the port.</summary>
[TestFixture]
public class InstanceProofTests
{
    private const string Ping = "/api/instance/ping?nonce=";
    private const string ThisComputer = "127.0.0.1";
    private static readonly string Nonce = new('a', 64);

    private string _folder = null!;

    [SetUp]
    public void SetUp() => _folder = Path.Combine(Path.GetTempPath(), $"kc-instance-{Guid.NewGuid():N}");

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private string SecretFile => Path.Combine(_folder, "instance-secret");

    [Test]
    public async Task The_proof_is_the_hmac_of_the_nonce_under_the_secret_of_this_start()
    {
        await using var app = await StartAsync();

        var secret = Convert.FromHexString(await File.ReadAllTextAsync(SecretFile));
        var answer = await CallAsync(app, Ping + Nonce, ThisComputer);

        secret.Length.ShouldBe(32);
        (await answer.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("proof").GetString()
            .ShouldBe(Convert.ToHexStringLower(HMACSHA256.HashData(secret, Convert.FromHexString(Nonce))));
    }

    [Test]
    public async Task A_folder_that_cannot_be_written_stops_the_start()
    {
        await File.WriteAllTextAsync(_folder, "a file where the folder should be");
        try
        {
            await Should.ThrowAsync<IOException>(() => StartAsync());
        }
        finally
        {
            File.Delete(_folder);
        }
    }

    [Test]
    public async Task Every_start_makes_a_new_secret()
    {
        await (await StartAsync()).DisposeAsync();
        var first = await File.ReadAllTextAsync(SecretFile);
        await using var second = await StartAsync();

        (await File.ReadAllTextAsync(SecretFile)).ShouldNotBe(first);
    }

    [Test]
    public async Task The_file_is_readable_by_the_current_user_only()
    {
        await using var app = await StartAsync();

        ShouldBeTheUsersOnly(SecretFile);
    }

    [Test]
    public async Task A_second_start_whose_port_is_taken_leaves_the_secret_of_the_running_app()
    {
        await using var running = Listening("http://127.0.0.1:0");
        await running.StartAsync();
        var secret = await File.ReadAllTextAsync(SecretFile);
        await using var second = Listening(running.Urls.Single());

        await Should.ThrowAsync<IOException>(() => second.StartAsync());

        (await File.ReadAllTextAsync(SecretFile)).ShouldBe(secret);
    }

    [Test]
    public async Task Before_the_secret_is_written_the_ping_proves_nothing_and_says_it_is_not_ready()
    {
        var probe = new EarlyCallProbe(SecretFile, app => CallAsync(app, Ping + Nonce, ThisComputer));
        await using var app = Build(KcHostingMode.Local, probe);
        probe.App = app;

        await app.StartAsync();

        probe.FileExisted.ShouldBeFalse();
        probe.Status.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await CallAsync(app, Ping + Nonce, ThisComputer)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task An_earlier_file_that_everyone_may_read_is_the_users_only_afterwards()
    {
        Directory.CreateDirectory(_folder);
        await File.WriteAllTextAsync(SecretFile, "earlier");
        if (OperatingSystem.IsWindows())
        {
            var file = new FileInfo(SecretFile);
            var security = file.GetAccessControl();
            security.AddAccessRule(new FileSystemAccessRule(
                new SecurityIdentifier(WellKnownSidType.WorldSid, null), FileSystemRights.Read, AccessControlType.Allow));
            file.SetAccessControl(security);
        }
        else
        {
            File.SetUnixFileMode(SecretFile, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.OtherRead);
        }

        await using var app = await StartAsync();

        ShouldBeTheUsersOnly(SecretFile);
    }

    [TestCase("")]
    [TestCase("abc")]
    [TestCase("zz00000000000000000000000000000000000000000000000000000000000000")]
    public async Task A_malformed_nonce_is_400(string nonce)
    {
        await using var app = await StartAsync();

        (await CallAsync(app, Ping + nonce, ThisComputer)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [TestCase("192.168.1.20", null)]
    [TestCase(null, null)]
    [TestCase(ThisComputer, "X-Forwarded-For")]
    [TestCase(ThisComputer, "Forwarded")]
    [TestCase(ThisComputer, "X-Real-IP")]
    public async Task A_caller_from_elsewhere_or_through_a_proxy_gets_404_also_with_a_bad_nonce(string? caller, string? header)
    {
        await using var app = await StartAsync();

        (await CallAsync(app, Ping + "bad", caller, header)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task The_server_mode_writes_no_secret_and_answers_404()
    {
        await using var app = await StartAsync(KcHostingMode.Server);

        (await CallAsync(app, Ping + Nonce, ThisComputer)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        File.Exists(SecretFile).ShouldBeFalse();
    }

    private static void ShouldBeTheUsersOnly(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            var rule = new FileInfo(path).GetAccessControl()
                .GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier))
                .Cast<FileSystemAccessRule>().ShouldHaveSingleItem();
            rule.IdentityReference.Value.ShouldBe(WindowsIdentity.GetCurrent().User!.Value);
        }
        else
        {
            File.GetUnixFileMode(path).ShouldBe(UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }

    private async Task<WebApplication> StartAsync(KcHostingMode mode = KcHostingMode.Local)
    {
        var app = Build(mode);
        await app.StartAsync();
        return app;
    }

    private WebApplication Build(KcHostingMode mode, IHostedService? earlier = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<IStartupFilter, TestCallerStartupFilter>();
        return Map(builder, mode, earlier);
    }

    private WebApplication Listening(string url)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls(url);
        return Map(builder, KcHostingMode.Local, null);
    }

    private WebApplication Map(WebApplicationBuilder builder, KcHostingMode mode, IHostedService? earlier)
    {
        builder.Services.Configure<CogiArtCommonOptions>(options => options.Hosting.Mode = mode);
        if (earlier is not null)
        {
            builder.Services.AddSingleton(earlier);
        }

        builder.Services.AddCogiArtCommonInstanceSecret();
        var app = builder.Build();
        app.MapCogiArtCommonInstanceProof(_folder);
        return app;
    }

    private static Task<HttpResponseMessage> CallAsync(WebApplication app, string path, string? caller, string? proxyHeader = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (caller is not null)
        {
            request.Headers.Add(ServerPipelineTests.CallerHeader, caller);
        }

        if (proxyHeader is not null)
        {
            request.Headers.TryAddWithoutValidation(proxyHeader, "203.0.113.7");
        }

        return app.GetTestClient().SendAsync(request);
    }
}
