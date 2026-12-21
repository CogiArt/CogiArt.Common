// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The services of the McpClient area without a web host: the test database through <see cref="McpClientTestDbContext"/>, Auth and
/// McpClient on (speech off), an ephemeral Data Protection key ring and the given clock.
/// </summary>
internal static class McpClientServices
{
    internal static ServiceProvider Build(TimeProvider time, Action<KcMcpClientOptions>? configure = null, Action<IServiceCollection>? services = null)
    {
        var collection = new ServiceCollection()
            .AddLogging(logging => logging.ClearProviders())
            .AddDbContext<McpClientTestDbContext>(options => options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention())
            .AddSingleton(time);
        collection.AddDataProtection();
        services?.Invoke(collection);
        collection.AddCogiArtCommon<McpClientTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Auth.Enabled = true;
            KcAuthOptionsTests.Valid(options.Auth);
            options.McpClient.Enabled = true;
            KcMcpClientOptionsTests.Valid(options.McpClient);
            configure?.Invoke(options.McpClient);
        });
        return collection.BuildServiceProvider();
    }
}
