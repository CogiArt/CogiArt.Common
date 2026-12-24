// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.McpClient.Remote;
using CogiArt.Common.Api.Speech.Cleanup;
using CogiArt.Common.Api.Speech.Stt;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Architecture;

/// <summary>
/// Every named outbound client the library registers has a primary handler that keeps and sends no cookie (a provider's
/// <c>Set-Cookie</c> must never come back on a later request), follows no redirect and uses no proxy. The registered names are read
/// from the registrations, so an eighth client fails the pinned list; the files that register a client are pinned as well, and each of
/// them must switch cookies and redirects off.
/// </summary>
[TestFixture]
public class OutboundPrimaryHandlerGuardTests
{
    private const string AddHttpClientCall = "AddHttpClient(";
    private const string NoCookies = "UseCookies = false";
    private const string NoRedirects = "AllowAutoRedirect = false";

    internal static readonly string[] LibraryClientNames =
    [
        LlmHttpClientNames.Llm, LlmHttpClientNames.Sync, LlmHttpClientNames.Discovery, LlmHttpClientNames.CloudStt,
        LocalSttContract.HttpClientName, LocalCleanupContract.HttpClientName, McpClientHttpClientNames.Remote, AppLinkHttpClientNames.Source,
        AppLinkHttpClientNames.SourceOfThisServer,
    ];

    [Test]
    public void Every_registered_client_has_a_primary_handler_without_cookies_redirects_or_proxy()
    {
        var collection = LibraryClients();
        using var services = collection.BuildServiceProvider();

        RegisteredNames(collection).ShouldBe(LibraryClientNames, ignoreOrder: true);
        foreach (var name in LibraryClientNames)
        {
            var primary = PrimaryHandler(services, name).ShouldBeOfType<SocketsHttpHandler>(name);
            primary.UseCookies.ShouldBeFalse(name);
            primary.AllowAutoRedirect.ShouldBeFalse(name);
            primary.UseProxy.ShouldBeFalse(name);
        }
    }

    [Test]
    public void Only_the_known_setup_files_register_a_client_and_each_switches_cookies_and_redirects_off()
    {
        var registering = RepositoryPaths.LibrarySourceFiles()
            .Where(path => File.ReadAllText(path).Contains(AddHttpClientCall, StringComparison.Ordinal))
            .ToList();

        registering.Select(Path.GetFileNameWithoutExtension).Order(StringComparer.Ordinal).ShouldBe(
            ["AppLinkHttpClientSetup", "LlmHttpClientSetup", "LocalCleanupHttpClientSetup", "LocalSttHttpClientSetup", "McpClientHttpClientSetup"]);
        foreach (var path in registering)
        {
            var source = File.ReadAllText(path);
            source.ShouldContain(NoCookies, customMessage: RepositoryPaths.Relative(path));
            source.ShouldContain(NoRedirects, customMessage: RepositoryPaths.Relative(path));
        }
    }

    internal static IServiceCollection LibraryClients() =>
        new ServiceCollection()
            .AddLogging()
            .AddCogiArtCommonLlmHttpClients()
            .AddLocalSttHttpClient()
            .AddLocalCleanupHttpClient()
            .AddMcpClientHttpClient()
            .AddAppLinkHttpClient();

    private static IEnumerable<string> RegisteredNames(IServiceCollection collection) =>
        collection
            .Where(descriptor => descriptor.ServiceType == typeof(IConfigureOptions<HttpClientFactoryOptions>))
            .Select(descriptor => descriptor.ImplementationInstance)
            .OfType<ConfigureNamedOptions<HttpClientFactoryOptions>>()
            .Select(options => options.Name)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal);

    private static HttpMessageHandler PrimaryHandler(IServiceProvider services, string name)
    {
        HttpMessageHandler current = services.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(name);
        while (current is DelegatingHandler { InnerHandler: { } inner })
        {
            current = inner;
        }

        return current;
    }
}
