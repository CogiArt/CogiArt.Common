// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// Both ends together as a setup and a timer run them: two processes joined by a pipe of the system's shell, the issuing app's real MCP
/// server on a loopback port, and its token check. Runs on Windows and Linux.
/// </summary>
[TestFixture]
[NonParallelizable]
public class AppPipeTests
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(90);
    private string _keys = null!;
    private WebApplication _issuer = null!;
    private string _address = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _keys = Directory.CreateTempSubdirectory("kc-app-pipe-").FullName;
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddAuthorization();
        builder.Services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, TestOwnerAuthenticationHandler>(TestOwnerAuthenticationHandler.SchemeName, configureOptions: null);
        AppPipeApps.AddIssuer(builder.Services, TestDatabase.ConnectionString);
        _issuer = builder.Build();
        _issuer.UseAuthentication();
        _issuer.UseAuthorization();
        _issuer.MapCogiArtCommonMcp(TestOwnerAuthenticationHandler.SchemeName);
        await _issuer.StartAsync();
        _address = _issuer.Urls.Single() + "/mcp";
    }

    [TearDown]
    public async Task TearDown()
    {
        await _issuer.DisposeAsync();
        Directory.Delete(_keys, recursive: true);
    }

    [Test]
    public async Task Issuing_renewing_and_refusing_through_a_real_pipe()
    {
        await ShouldExitAsync(0, "--app-token issue receiver", $"--app-connection pair issuer {_address}");
        var issued = await TokenAsync();
        var paired = await ConnectionAsync();
        paired.RemoteTokenId.ShouldBe(issued.Id);
        paired.DisplaySuffix.ShouldBe(issued.DisplaySuffix);
        issued.LastUsedUtc.ShouldNotBeNull();
        (await PoliciesAsync()).ShouldBe(
            new Dictionary<string, McpClientToolPolicy> { [AppPipeApps.Tool] = McpClientToolPolicy.Confirm, ["probe_delete"] = McpClientToolPolicy.Off },
            ignoreOrder: true);

        await ShouldExitAsync(0, "--app-token renew receiver", "--app-connection renew issuer");
        var renewed = await TokenAsync();
        var connection = await ConnectionAsync();
        renewed.Id.ShouldBe(issued.Id);
        renewed.TokenHash.ShouldNotBe(issued.TokenHash);
        renewed.RenewalHash.ShouldBeNull();
        connection.Id.ShouldBe(paired.Id);
        connection.DisplaySuffix.ShouldBe(renewed.DisplaySuffix);
        connection.PreviousTokenProtected.ShouldBeNull();
        connection.TokenRenewedUtc.ShouldNotBeNull();
        await ShouldExitAsync(KcAppConnectionCommandLine.NotDueExitCode, "--app-connection due issuer");

        await ShouldExitAsync(0, "--app-token deny receiver");
        await ShouldExitAsync(0, "--app-connection due issuer");
        await ShouldExitAsync(KcAppConnectionCommandLine.NoSecretExitCode, "--app-token renew receiver", "--app-connection renew issuer");
        (await TokenAsync()).RevokedUtc.ShouldNotBeNull();
        (await ConnectionAsync()).TokenRenewalFailedUtc.ShouldNotBeNull();
    }

    private async Task ShouldExitAsync(int expected, params string[] commands)
    {
        var program = Path.GetFileNameWithoutExtension(Environment.ProcessPath!).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            ? Environment.ProcessPath!
            : "dotnet";
        var line = string.Join(" | ", commands.Select(command => $"\"{program}\" \"{typeof(Program).Assembly.Location}\" {command}"));
        var start = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd.exe", $"/d /s /c \"{line}\"")
            : new ProcessStartInfo("/bin/sh", ["-c", line]);
        start.Environment[AppPipeApps.DatabaseVariable] = TestDatabase.ConnectionString;
        start.Environment[AppPipeApps.KeyRingVariable] = _keys;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        start.UseShellExecute = false;
        start.CreateNoWindow = true;
        using var process = Process.Start(start).ShouldNotBeNull();
        using var deadline = new CancellationTokenSource(Deadline);
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(deadline.Token);
            var error = await process.StandardError.ReadToEndAsync(deadline.Token);
            await process.WaitForExitAsync(deadline.Token);
            process.ExitCode.ShouldBe(expected, error);
            (await output + error).ShouldNotContain(McpAppTokenLine.Mark);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }
    }

    private static async Task<McpAccessToken> TokenAsync()
    {
        await using var context = TestDatabase.CreateMcpContext();
        return await context.Set<McpAccessToken>().AsNoTracking().SingleAsync();
    }

    private static async Task<McpClientConnection> ConnectionAsync()
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        return await context.Set<McpClientConnection>().AsNoTracking().SingleAsync();
    }

    private static async Task<Dictionary<string, McpClientToolPolicy>> PoliciesAsync()
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        return await context.Set<McpClientTool>().AsNoTracking().ToDictionaryAsync(tool => tool.Name, tool => tool.Policy);
    }
}
