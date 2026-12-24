// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Architecture;

/// <summary>
/// Outbound HTTP of the library stays in the classes an including app can allow-list by their name: a file that builds or sends a
/// request (<c>IHttpClientFactory</c>, <c>HttpRequestMessage</c>, <c>new HttpClient</c>, <c>.SendAsync(</c>) must be named
/// <c>*SttClient</c>, <c>*SpeechProviderClient</c>, <c>*CleanupClient</c>, <c>*TtsClient</c>, <c>*LlmProviderClient</c> or <c>*McpServerClient</c> (the McpClient area's remote client); the exceptions are
/// the key handler of the named client of the speech service, the observing handler of the model update client and the size cap handler
/// of the model client, the session-end bound and the tool-call send marker of the McpClient area (all <c>DelegatingHandler</c>s that pass the request on) and the LLM provider factory (it creates named clients and sends nothing); the client of the shared sign-in to the linked source and the https check of the calls to the source (a <c>DelegatingHandler</c>).
/// </summary>
[TestFixture]
public partial class OutboundHttpGuardTests
{
    private static readonly string[] AllowedSuffixes = ["SttClient", "SpeechProviderClient", "CleanupClient", "TtsClient", "LlmProviderClient", "McpServerClient"];
    private static readonly string[] AllowedFiles = ["AppLinkServerHttpsHandler", "AppLinkSourceClient", "LocalSttApiKeyHandler", "LlmProviderFactory", "McpClientCallSendHandler", "McpClientSessionEndHandler", "ResponseObservingHandler", "ResponseSizeCapHandler", "SignInSourceClient"];

    [Test]
    public void Only_classes_with_an_allowed_client_suffix_send_http()
    {
        var offenders = RepositoryPaths.LibrarySourceFiles()
            .Where(path => IsOffender(Path.GetFileNameWithoutExtension(path), File.ReadAllText(path)))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void The_files_that_send_http_today_are_the_known_clients()
    {
        var senders = RepositoryPaths.LibrarySourceFiles()
            .Where(path => OutboundCall().IsMatch(File.ReadAllText(path)))
            .Select(Path.GetFileNameWithoutExtension)
            .Order(StringComparer.Ordinal)
            .ToList();

        senders.ShouldBe(
        [
            "AnthropicLlmProviderClient", "AppLinkServerHttpsHandler", "AppLinkSourceClient", "BaseHttpLlmProviderClient", "CloudSttClient", "ConnectivityProbeLlmProviderClient",
            "DeepSeekLlmProviderClient", "GeminiLlmProviderClient",
            "GenericOpenAiCompatibleLlmProviderClient",
            "LlmProviderFactory", "LocalCleanupClient", "LocalSttApiKeyHandler", "LocalSttClient", "LocalTtsClient", "McpClientCallSendHandler", "McpClientSessionEndHandler",
            "MistralLlmProviderClient",
            "ModelEndpointLlmProviderClient",
            "OpenAiCompatibleLlmProviderClient", "RemoteMcpServerClient", "ResponseObservingHandler", "ResponseSizeCapHandler", "SignInSourceClient",
            "StoredKeyCloudSpeechProviderClient",
        ]);
    }

    [Test]
    public void The_rule_flags_a_service_that_sends_and_ignores_a_service_method_named_get_async()
    {
        IsOffender("FooService", "await client.SendAsync(request, cancellationToken);").ShouldBeTrue();
        IsOffender("FooService", "return await service.GetAsync(cancellationToken);").ShouldBeFalse();
        IsOffender("FooTtsClient", "await client.SendAsync(request, cancellationToken);").ShouldBeFalse();
    }

    private static bool IsOffender(string typeName, string source) =>
        OutboundCall().IsMatch(source)
        && !AllowedSuffixes.Any(suffix => typeName.EndsWith(suffix, StringComparison.Ordinal))
        && !AllowedFiles.Contains(typeName, StringComparer.Ordinal);

    [GeneratedRegex(@"IHttpClientFactory|HttpRequestMessage|new HttpClient\b|\.SendAsync\(")]
    private static partial Regex OutboundCall();
}
