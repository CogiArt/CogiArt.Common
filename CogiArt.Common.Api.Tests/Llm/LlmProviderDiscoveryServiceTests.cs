// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Discovery;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Sync;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// The provider discovery (ported from the app's discovery handler tests): the catalogue entries not stored yet, each probed once
/// without a key; a web search only through the app's port, which runs while no model update runs and whose candidates follow the
/// catalogue ones.
/// </summary>
[TestFixture]
public class LlmProviderDiscoveryServiceTests
{
    private const string GroqUrl = "https://api.groq.com/openai/v1/";
    private const string WebUrl = "https://llm.example.org/v1/";

    private ILlmSettingsRepository _repository = null!;
    private List<LlmProviderSetting> _stored = null!;
    private FuncHttpMessageHandler _handler = null!;
    private Dictionary<string, HttpStatusCode> _statusByUrl = null!;
    private LlmModelSyncGate _gate = null!;

    [SetUp]
    public void SetUp()
    {
        _stored = [];
        _repository = Substitute.For<ILlmSettingsRepository>();
        _repository.ListProvidersAsync(Arg.Any<CancellationToken>()).Returns(_ => _stored.ToList());
        _statusByUrl = [];
        _handler = new FuncHttpMessageHandler((request, _) =>
        {
            var baseUrl = request.RequestUri!.AbsoluteUri[..^"models".Length];
            return Task.FromResult(new HttpResponseMessage(_statusByUrl.GetValueOrDefault(baseUrl, HttpStatusCode.OK)));
        });
        _gate = new LlmModelSyncGate();
    }

    [TearDown]
    public void TearDown() => _handler.Dispose();

    [Test]
    public async Task Without_stored_providers_every_catalog_entry_is_a_candidate_probed_once_with_web_search_not_available()
    {
        var discovery = (await Service().DiscoverAsync(webSearch: false, CancellationToken.None)).ShouldNotBeNull();

        discovery.WebSearch.ShouldBe(WebSearchAvailability.NotAvailable);
        discovery.WebSearchTokensCharged.ShouldBeNull();
        discovery.Candidates.Select(candidate => candidate.ProviderId)
            .ShouldBe(KnownLlmProviderCatalog.Entries.Select(entry => entry.ProviderId));
        discovery.Candidates.ShouldAllBe(candidate =>
            candidate.Source == ProviderCandidateSource.Catalog && candidate.Connectivity == ProviderConnectivity.Reachable);
        ProbedUrls().ShouldBe(KnownLlmProviderCatalog.Entries.Select(entry => entry.BaseUrl + "models"), ignoreOrder: true);
    }

    [Test]
    public async Task An_entry_whose_id_or_base_url_is_known_in_any_letter_case_or_without_slash_is_left_out_and_not_probed()
    {
        _stored.Add(Stored("GROQ", "https://example.org/other/"));
        _stored.Add(Stored("my-router", "  HTTPS://OPENROUTER.AI/api/v1 "));

        var discovery = (await Service().DiscoverAsync(webSearch: false, CancellationToken.None)).ShouldNotBeNull();

        var ids = discovery.Candidates.Select(candidate => candidate.ProviderId).ToList();
        ids.ShouldNotContain("groq");
        ids.ShouldNotContain("openrouter");
        ProbedUrls().ShouldNotContain(GroqUrl + "models");
        ProbedUrls().ShouldNotContain("https://openrouter.ai/api/v1/models");
    }

    [Test]
    public async Task A_candidate_carries_the_catalog_data_and_its_own_probe_result()
    {
        _statusByUrl[GroqUrl] = HttpStatusCode.Unauthorized;

        var discovery = (await Service().DiscoverAsync(webSearch: false, CancellationToken.None)).ShouldNotBeNull();

        var groq = discovery.Candidates.Single(candidate => candidate.ProviderId == "groq");
        (groq.ProviderName, groq.BaseUrl, groq.RequiresApiKey, groq.DocsUrl, groq.Connectivity).ShouldBe(
            ("Groq", GroqUrl, true, "https://console.groq.com/docs/openai", ProviderConnectivity.ReachableNeedsKey));
    }

    [Test]
    public async Task Without_a_web_search_port_a_web_request_answers_not_available()
    {
        var discovery = (await Service(new NoLlmProviderWebSearch()).DiscoverAsync(webSearch: true, CancellationToken.None)).ShouldNotBeNull();

        discovery.WebSearch.ShouldBe(WebSearchAvailability.NotAvailable);
        discovery.Candidates.ShouldAllBe(candidate => candidate.Source == ProviderCandidateSource.Catalog);
    }

    [Test]
    public async Task The_candidates_of_the_web_search_port_follow_the_catalog_and_are_probed_like_them()
    {
        var webSearch = Substitute.For<ILlmProviderWebSearch>();
        IReadOnlyCollection<LlmProviderCandidate>? known = null;
        webSearch.SearchAsync(Arg.Do<IReadOnlyCollection<LlmProviderCandidate>>(value => known = value), Arg.Any<CancellationToken>())
            .Returns(new LlmProviderWebSearchResult(
                WebSearchAvailability.Done,
                [new LlmProviderCandidate("example", "Example", WebUrl, null, true, null, ProviderCandidateSource.Web, ProviderConnectivity.Unknown)],
                42));
        _statusByUrl[WebUrl] = HttpStatusCode.Forbidden;

        var discovery = (await Service(webSearch).DiscoverAsync(webSearch: true, CancellationToken.None)).ShouldNotBeNull();

        discovery.WebSearch.ShouldBe(WebSearchAvailability.Done);
        discovery.WebSearchTokensCharged.ShouldBe(42);
        var last = discovery.Candidates[^1];
        (last.ProviderId, last.Source, last.Connectivity).ShouldBe(("example", ProviderCandidateSource.Web, ProviderConnectivity.ReachableNeedsKey));
        known.ShouldNotBeNull().Select(candidate => candidate.ProviderId).ShouldBe(KnownLlmProviderCatalog.Entries.Select(entry => entry.ProviderId));
    }

    [Test]
    public async Task A_web_search_while_a_model_update_holds_the_gate_answers_null_and_the_plain_call_still_works()
    {
        var webSearch = Substitute.For<ILlmProviderWebSearch>();
        using var held = _gate.TryEnter();

        var refused = await Service(webSearch).DiscoverAsync(webSearch: true, CancellationToken.None);
        var plain = await Service(webSearch).DiscoverAsync(webSearch: false, CancellationToken.None);

        refused.ShouldBeNull();
        plain.ShouldNotBeNull();
        await webSearch.DidNotReceiveWithAnyArgs().SearchAsync(default!, default);
    }

    [Test]
    public async Task Without_the_web_flag_the_port_is_never_asked()
    {
        var webSearch = Substitute.For<ILlmProviderWebSearch>();

        await Service(webSearch).DiscoverAsync(webSearch: false, CancellationToken.None);

        await webSearch.DidNotReceiveWithAnyArgs().SearchAsync(default!, default);
    }

    private List<string> ProbedUrls()
    {
        lock (_handler.Requests)
        {
            return _handler.Requests.Select(request => request.RequestUri!.AbsoluteUri).ToList();
        }
    }

    private LlmProviderDiscoveryService Service(ILlmProviderWebSearch? webSearch = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(LlmHttpClientNames.Discovery).Returns(_ => new HttpClient(_handler, disposeHandler: false));
        var probe = new ConnectivityProbeLlmProviderClient(factory, NullLogger<ConnectivityProbeLlmProviderClient>.Instance);
        return new LlmProviderDiscoveryService(_repository, probe, webSearch ?? new NoLlmProviderWebSearch(), _gate);
    }

    private static LlmProviderSetting Stored(string providerId, string baseUrl) => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId, BaseUrl = baseUrl, RequiresApiKey = true,
    };
}
