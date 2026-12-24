// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The two apps of <see cref="AppPipeTests"/> over one test database: the issuing one, as the test's server and as a command, and the
/// receiving one as a command. A command runs in a process of its own (<see cref="Program"/>) and gets the database and the key ring from
/// the environment, because the test process holds the lock of the test database.
/// </summary>
internal static class AppPipeApps
{
    internal const string DatabaseVariable = "KC_TEST_PIPE_DB";
    internal const string KeyRingVariable = "KC_TEST_PIPE_KEYS";
    internal const string Issuer = "issuer";
    internal const string Receiver = "receiver";
    internal const string Tool = "probe_echo";
    private const string IssuerServer = "issuing-app";

    internal static void AddIssuer(IServiceCollection services, string database)
    {
        services.AddDbContext<McpOnlyTestDbContext>(options => options.UseNpgsql(database).UseSnakeCaseNamingConvention());
        services.AddCogiArtCommonMcpTool<ProbeTools.Echo>();
        services.AddCogiArtCommonMcpTool<ProbeTools.Delete>();
        services.AddCogiArtCommon<McpOnlyTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Mcp.Enabled = true;
            options.Mcp.SingleOwner = true;
            KcMcpOptionsTests.Valid(options.Mcp);
            options.Mcp.ServerName = IssuerServer;
            options.Mcp.Scopes = ["work"];
            options.Mcp.DefaultScope = "work";
            options.Mcp.AppPartners = [new KcMcpAppPartner(Receiver, "Receiving app", "work")];
        });
    }

    internal static async Task<int> RunAsync(string[] args)
    {
        var database = TestDatabase.Require(Environment.GetEnvironmentVariable(DatabaseVariable) ?? string.Empty);
        var services = new ServiceCollection().AddLogging().AddSingleton(TimeProvider.System);
        if (KcAppTokenCommandLine.IsRequested(args))
        {
            AddIssuer(services, database);
            await using var issuer = services.BuildServiceProvider();
            return await KcAppTokenCommandLine.RunAsync(issuer, args, Console.Out, Console.Error);
        }

        services.AddDbContext<McpClientTestDbContext>(options => options.UseNpgsql(database).UseSnakeCaseNamingConvention());
        services.AddDataProtection()
            .SetApplicationName(Receiver)
            .PersistKeysToFileSystem(new DirectoryInfo(Environment.GetEnvironmentVariable(KeyRingVariable)!));
        services.AddCogiArtCommon<McpClientTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Auth.Enabled = true;
            KcAuthOptionsTests.Valid(options.Auth);
            options.McpClient.Enabled = true;
            KcMcpClientOptionsTests.Valid(options.McpClient);
            options.McpClient.AppPartners = [new KcMcpClientAppPartner(Issuer, "Issuing app", IssuerServer, [Tool])];
        });
        await using var receiver = services.BuildServiceProvider();
        return await KcAppConnectionCommandLine.RunAsync(receiver, args, Console.In, Console.Out, Console.Error);
    }
}
