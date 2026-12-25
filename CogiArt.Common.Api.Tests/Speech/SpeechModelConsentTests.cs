// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Voice;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// Without <see cref="KcSpeechOptions.AutoInstallModels"/> (the default) the library never asks the speech service to download a model
/// by itself: none of its own triggers posts an installation, it only lists and reports what is missing. Only the owner's explicit
/// request (<c>POST api/speech/models/install</c>) installs, exactly the named models, one attempt per request. The speech service
/// here is a fake; nothing is downloaded.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SpeechModelConsentTests
{
    private const string InstallPath = "/api/speech/models/install";
    private const string StatusPath = "/api/speech/status";

    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(200);

    private FakeService _service = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _service = new FakeService();
    }

    [Test]
    public void The_switch_is_off_unless_the_app_sets_it() => new KcSpeechOptions().AutoInstallModels.ShouldBeFalse();

    [Test]
    public async Task App_start_lists_and_reports_the_missing_models_and_installs_none()
    {
        await using var host = await StartAsync();

        await WaitForStateAsync(host, SpeechModelInstallState.NotInstalled);

        _service.Posts.ShouldBeEmpty();
    }

    [Test]
    public async Task Saving_the_speech_settings_installs_none()
    {
        await using var host = await StartAsync();
        await WaitForStateAsync(host, SpeechModelInstallState.NotInstalled);
        var lists = _service.Lists;

        (await host.Client.PutAsJsonAsync("/api/speech/settings", new { engine = "LocalStt", recognitionModel = SpeechModelIds.Ribbon }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await ShouldOnlyListAgainAsync(lists);
    }

    [Test]
    public async Task The_switch_for_spoken_replies_installs_none()
    {
        await using var host = await StartAsync();
        await WaitForStateAsync(host, SpeechModelInstallState.NotInstalled);
        var lists = _service.Lists;

        (await host.Client.PutAsJsonAsync("/api/speech/voice/spoken-replies", new { spokenReplies = false }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await ShouldOnlyListAgainAsync(lists);
    }

    [Test]
    public async Task Taking_shared_settings_installs_none()
    {
        await using var host = await StartAsync();
        await WaitForStateAsync(host, SpeechModelInstallState.NotInstalled);
        var lists = _service.Lists;

        await using (var scope = host.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetServices<IAppLinkSectionConsumer>()
                .Single(consumer => consumer.Section == AppLinkProtocol.SpeechSection).Taken();
        }

        await ShouldOnlyListAgainAsync(lists);
    }

    [Test]
    public async Task A_changed_model_list_installs_none()
    {
        await using var host = await StartAsync();
        await WaitForStateAsync(host, SpeechModelInstallState.NotInstalled);
        var lists = _service.Lists;
        _service.Add(SpeechModelIds.Recognition);

        await host.Services.GetRequiredService<SpeechModelInventory>().RefreshAsync(CancellationToken.None);

        await ShouldOnlyListAgainAsync(lists + 1);
    }

    [Test]
    public async Task A_service_that_appears_only_later_is_listed_and_still_gets_no_installation()
    {
        _service.Down = true;
        await using var host = await StartAsync();
        await WaitForStateAsync(host, SpeechModelInstallState.FailedWillRetry);
        _service.Down = false;

        host.Services.GetRequiredService<SpeechModelInstallTrigger>().Request();
        await WaitForStateAsync(host, SpeechModelInstallState.NotInstalled);

        _service.Posts.ShouldBeEmpty();
    }

    [Test]
    public async Task A_speech_service_that_comes_up_after_the_app_and_has_no_model_is_shown_at_the_next_status()
    {
        _service.Down = true;
        await using var host = await StartAsync();
        await WaitForStateAsync(host, SpeechModelInstallState.FailedWillRetry);
        _service.Down = false;

        var missing = await MissingAsync(host);

        missing.Select(model => model.GetProperty("id").GetString()).ShouldBe([SpeechModelIds.Recognition, SpeechModelIds.Voice]);
        await WaitForStateAsync(host, SpeechModelInstallState.NotInstalled);
        _service.Posts.ShouldBeEmpty();
    }

    [Test]
    public async Task The_status_names_the_missing_models_with_size_source_and_licence()
    {
        await using var host = await StartAsync();
        await WaitForStateAsync(host, SpeechModelInstallState.NotInstalled);

        var missing = await MissingAsync(host);

        missing.Select(model => model.GetProperty("id").GetString()).ShouldBe([SpeechModelIds.Recognition, SpeechModelIds.Voice]);
        missing.ShouldAllBe(model => model.GetProperty("state").GetString() == "Missing");
        missing[0].GetProperty("sizeBytes").GetInt64().ShouldBe(487_638_082);
        missing[0].GetProperty("source").GetString()
            .ShouldBe("https://github.com/HeribertG/Klacks.Stt/releases/tag/speech-model-parakeet-tdt-0.6b-v3-int8-r1");
        missing[0].GetProperty("licence").GetString().ShouldBe("CC-BY-4.0 (NVIDIA)");
        missing[1].GetProperty("sizeBytes").GetInt64().ShouldBe(128_774_318);
        missing[1].GetProperty("source").GetString().ShouldBe("github.com/k2-fsa/sherpa-onnx");
    }

    [Test]
    public async Task The_request_installs_exactly_the_named_models()
    {
        await using var host = await StartAsync();
        await WaitForStateAsync(host, SpeechModelInstallState.NotInstalled);

        (await RequestAsync(host, SpeechModelIds.Voice)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await UntilAsync(() => _service.Installed.Contains(SpeechModelIds.Voice));
        await WaitForStateAsync(host, SpeechModelInstallState.NotInstalled);

        _service.Posts.ShouldBe([SpeechModelIds.Voice]);
        (await MissingAsync(host)).Select(model => model.GetProperty("id").GetString()).ShouldBe([SpeechModelIds.Recognition]);
    }

    [Test]
    public async Task The_request_for_every_shown_model_ends_ready_and_leaves_nothing_to_show()
    {
        await using var host = await StartAsync();
        await WaitForStateAsync(host, SpeechModelInstallState.NotInstalled);

        (await RequestAsync(host, SpeechModelIds.Recognition, SpeechModelIds.Voice)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await WaitForStateAsync(host, SpeechModelInstallState.Ready);

        _service.Posts.ShouldBe([SpeechModelIds.Recognition, SpeechModelIds.Voice]);
        (await StatusAsync(host)).TryGetProperty("missingModels", out _).ShouldBeFalse();
    }

    [Test]
    public async Task A_second_request_while_a_model_loads_starts_nothing_twice()
    {
        var gate = _service.Hold();
        await using var host = await StartAsync();
        await WaitForStateAsync(host, SpeechModelInstallState.NotInstalled);

        await RequestAsync(host, SpeechModelIds.Voice);
        await UntilAsync(() => _service.Posts.Count == 1);
        (await MissingAsync(host)).Single(model => model.GetProperty("id").GetString() == SpeechModelIds.Voice)
            .GetProperty("state").GetString().ShouldBe("Installing");
        (await RequestAsync(host, SpeechModelIds.Voice)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        gate.SetResult();
        await UntilAsync(() => _service.Installed.Contains(SpeechModelIds.Voice));
        await Task.Delay(Settle);

        _service.Posts.ShouldBe([SpeechModelIds.Voice]);
    }

    [TestCase(HttpStatusCode.BadGateway, "ServiceError")]
    [TestCase(HttpStatusCode.NotFound, "UnknownModel")]
    public async Task A_failed_installation_is_shown_and_not_tried_again_without_a_new_request(HttpStatusCode answer, string failure)
    {
        _service.InstallAnswer = answer;
        await using var host = await StartAsync();
        await WaitForStateAsync(host, SpeechModelInstallState.NotInstalled);

        await RequestAsync(host, SpeechModelIds.Voice);
        await UntilAsync(async () => (await MissingAsync(host)).Any(model => model.GetProperty("state").GetString() == "Failed"));
        var lists = _service.Lists;
        host.Services.GetRequiredService<SpeechModelInstallTrigger>().Request();
        await UntilAsync(() => _service.Lists > lists);
        await Task.Delay(Settle);

        _service.Posts.ShouldBe([SpeechModelIds.Voice]);
        (await MissingAsync(host)).Single(model => model.GetProperty("id").GetString() == SpeechModelIds.Voice)
            .GetProperty("failure").GetString().ShouldBe(failure);
    }

    [Test]
    public async Task A_refused_key_still_reports_that_the_admin_key_is_needed()
    {
        _service.InstallAnswer = HttpStatusCode.Unauthorized;
        await using var host = await StartAsync();
        await WaitForStateAsync(host, SpeechModelInstallState.NotInstalled);

        await RequestAsync(host, SpeechModelIds.Recognition, SpeechModelIds.Voice);
        await WaitForStateAsync(host, SpeechModelInstallState.NeedsAdminKey);
        await RequestAsync(host, SpeechModelIds.Voice);
        await Task.Delay(Settle);

        _service.Posts.ShouldBe([SpeechModelIds.Recognition]);
        host.Services.GetRequiredService<SpeechModelInstallStatus>().Current.ShouldBe(SpeechModelInstallState.NeedsAdminKey);
    }

    [TestCase("https://example.org/model.tar.bz2")]
    [TestCase("no-such-model")]
    [TestCase(SpeechModelIds.Ribbon)]
    public async Task Only_a_model_the_app_shows_can_be_named(string modelId)
    {
        await using var host = await StartAsync();
        await WaitForStateAsync(host, SpeechModelInstallState.NotInstalled);

        (await RequestAsync(host, SpeechModelIds.Voice, modelId)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await Task.Delay(Settle);

        _service.Posts.ShouldBeEmpty();
    }

    [Test]
    public async Task An_empty_request_is_refused_and_so_is_one_while_speech_is_off()
    {
        await using var host = await StartAsync();
        await WaitForStateAsync(host, SpeechModelInstallState.NotInstalled);

        (await RequestAsync(host)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await host.Client.PutAsJsonAsync("/api/speech/settings", new { engine = "None" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await RequestAsync(host, SpeechModelIds.Voice)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        _service.Posts.ShouldBeEmpty();
    }

    [Test]
    public async Task A_server_with_an_old_configuration_and_its_models_installed_runs_as_before()
    {
        _service.Add(SpeechModelIds.Recognition);
        _service.Add(SpeechModelIds.Voice);

        await using var host = await StartAsync(speech => speech.InstallKey = "admin-key-of-the-old-env");
        await WaitForStateAsync(host, SpeechModelInstallState.Ready);

        var status = await StatusAsync(host);
        status.GetProperty("ready").GetBoolean().ShouldBeTrue();
        status.GetProperty("chosenModel").GetString().ShouldBe("Ready");
        status.TryGetProperty("missingModels", out _).ShouldBeFalse();
        _service.Posts.ShouldBeEmpty();
    }

    [Test]
    public async Task A_settings_only_app_has_no_install_route()
    {
        await using var host = await TestHost.StartSpeechAsync(speech => speech.SettingsOnly = true);

        (await RequestAsync(host, SpeechModelIds.Voice)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private Task<TestHost> StartAsync(Action<KcSpeechOptions>? speech = null) =>
        TestHost.StartSpeechAsync(
            speech,
            services => services.WithModelInstaller().AddHttpClient(LocalSttContract.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => _service.Handler()));

    private static Task<HttpResponseMessage> RequestAsync(TestHost host, params string[] modelIds) =>
        host.Client.PostAsJsonAsync(InstallPath, new { modelIds });

    private static async Task<JsonElement> StatusAsync(TestHost host) =>
        JsonDocument.Parse(await host.Client.GetStringAsync(StatusPath)).RootElement.Clone();

    private static async Task<IReadOnlyList<JsonElement>> MissingAsync(TestHost host) =>
        (await StatusAsync(host)).TryGetProperty("missingModels", out var missing) ? [.. missing.EnumerateArray()] : [];

    private async Task ShouldOnlyListAgainAsync(int listsBefore)
    {
        await UntilAsync(() => _service.Lists > listsBefore);
        await Task.Delay(Settle);
        _service.Posts.ShouldBeEmpty();
    }

    private static Task WaitForStateAsync(TestHost host, SpeechModelInstallState state)
    {
        var status = host.Services.GetRequiredService<SpeechModelInstallStatus>();
        return UntilAsync(() => status.Current == state);
    }

    private static Task UntilAsync(Func<bool> reached) => UntilAsync(() => Task.FromResult(reached()));

    private static async Task UntilAsync(Func<Task<bool>> reached)
    {
        using var limit = new CancellationTokenSource(WaitLimit);
        while (!await reached())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10), limit.Token);
        }
    }

    /// <summary>A speech service that lists what it has and notes every installation call; it downloads nothing.</summary>
    private sealed class FakeService
    {
        private readonly HashSet<string> _installed = new(StringComparer.Ordinal);
        private readonly List<string> _posts = [];
        private TaskCompletionSource? _hold;
        private int _lists;

        public bool Down { get; set; }

        public HttpStatusCode InstallAnswer { get; set; } = HttpStatusCode.Created;

        public int Lists => Volatile.Read(ref _lists);

        public IReadOnlyList<string> Posts
        {
            get { lock (_installed) { return [.. _posts]; } }
        }

        public IReadOnlyList<string> Installed
        {
            get { lock (_installed) { return [.. _installed]; } }
        }

        public void Add(string id)
        {
            lock (_installed) { _installed.Add(id); }
        }

        public TaskCompletionSource Hold() => _hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public FakeLocalSttService Handler() => new(async (request, token) =>
        {
            if (Down)
            {
                throw new HttpRequestException("not up");
            }

            if (request.Method == HttpMethod.Post)
            {
                var id = Uri.UnescapeDataString(request.Uri.Segments[^1]);
                lock (_installed) { _posts.Add(id); }
                if (_hold is { } hold)
                {
                    await hold.Task.WaitAsync(token);
                }

                if (InstallAnswer == HttpStatusCode.Created)
                {
                    Add(id);
                }

                return new HttpResponseMessage(InstallAnswer);
            }

            if (request.Uri.AbsolutePath.EndsWith("/health", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK);
            }

            Interlocked.Increment(ref _lists);
            var data = string.Join(',', Installed.Select(id => $"{{\"id\":\"{id}\"}}"));
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($"{{\"data\":[{data}]}}", Encoding.UTF8, "application/json"),
            };
        });
    }
}
