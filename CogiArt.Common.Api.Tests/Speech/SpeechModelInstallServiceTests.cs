// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// The background service that installs the speech models by itself, on a hand-moved clock (the reference app's tests ported): it
/// starts a pass at once, tries again after a failure (the speech service not up yet) with a growing wait and then only waits until a
/// pass is requested; with speech switched off it looks again later; while the service installs a model for someone else it looks again
/// after a short wait without growing it; after a refusal (admin key, refused model) it only lists the models every interval and turns
/// ready once an admin installed them, never posting by time; a Retry-After lengthens the backoff, capped; a pass that throws counts as failed and is logged by exception type only; stopping the
/// application ends it quietly.
/// </summary>
[TestFixture]
public class SpeechModelInstallServiceTests
{
    private const string SecretMarker = "service-words-marker-5c2e";

    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    private ManualTimeProvider _time = null!;
    private FakeSpeechSettingsRepository _repository = null!;
    private ILocalSpeechModelsClient _client = null!;
    private SpeechModelInstallStatus _status = null!;
    private SpeechModelInstallTrigger _trigger = null!;
    private SpeechModelInstallRetryHint _hint = null!;
    private IOptions<CogiArtCommonOptions> _options = null!;
    private LogCapture _logs = null!;
    private ServiceProvider _provider = null!;
    private SpeechModelInstallService _service = null!;
    private int _listCalls;

    [SetUp]
    public void SetUp()
    {
        _time = new ManualTimeProvider(Now);
        _repository = new FakeSpeechSettingsRepository();
        _client = Substitute.For<ILocalSpeechModelsClient>();
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(SpeechModelInstallOutcome.Installed);
        _status = new SpeechModelInstallStatus();
        _trigger = new SpeechModelInstallTrigger();
        _hint = new SpeechModelInstallRetryHint();
        _logs = new LogCapture();
        _listCalls = 0;
        var options = Options.Create(new CogiArtCommonOptions { Speech = new KcSpeechOptions { LocalSttUrl = TestSpeechTarget.LocalAddress, InstallKey = "admin-key-5d", AutoInstallModels = true } });
        _options = options;
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(new LoggerFactory([new CapturingLoggerProvider(_logs)]));
        services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
        services.AddSingleton<ISpeechSettingsRepository>(_repository);
        services.AddSingleton(options);
        services.AddSingleton(new LocalSpeechTarget(options));
        services.AddSingleton(_client);
        services.AddSingleton(_status);
        services.AddSingleton<TimeProvider>(_time);
        services.AddScoped<SpeechModelInstaller>();
        _provider = services.BuildServiceProvider();
        _service = new SpeechModelInstallService(
            _provider.GetRequiredService<IServiceScopeFactory>(), _status, _trigger, _hint, options, _time, new CapturingLogger<SpeechModelInstallService>(_logs));
    }

    [TearDown]
    public async Task TearDown()
    {
        await _service.StopAsync(CancellationToken.None);
        _service.Dispose();
        _trigger.Dispose();
        await _provider.DisposeAsync();
    }

    [Test]
    public async Task A_service_that_is_not_up_yet_is_asked_again_with_a_growing_wait_until_the_models_are_installed()
    {
        ListAnswers(null, null, new HashSet<string>(StringComparer.Ordinal));

        var firstWait = _time.NextTimerCreated();
        await _service.StartAsync(CancellationToken.None);
        await firstWait.WaitAsync(WaitLimit);
        _listCalls.ShouldBe(1);
        _status.Current.ShouldBe(SpeechModelInstallState.FailedWillRetry);

        var secondWait = _time.NextTimerCreated();
        _time.Advance(TimeSpan.FromSeconds(SpeechModelInstallRules.FirstRetrySeconds - 1));
        _listCalls.ShouldBe(1);
        _time.Advance(TimeSpan.FromSeconds(1));
        await secondWait.WaitAsync(WaitLimit);
        _listCalls.ShouldBe(2);

        _time.Advance(SpeechModelInstallRules.RetryDelay(2) - TimeSpan.FromSeconds(1));
        _listCalls.ShouldBe(2);
        _time.Advance(TimeSpan.FromSeconds(1));
        await UntilReadyAsync();

        _listCalls.ShouldBe(3);
        _status.Current.ShouldBe(SpeechModelInstallState.Ready);
        await _client.Received(1).InstallAsync(Arg.Any<string>(), SpeechModelIds.Recognition, Arg.Any<CancellationToken>());
        await _client.Received(1).InstallAsync(Arg.Any<string>(), SpeechModelIds.Voice, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Models_that_are_there_need_one_pass_and_no_installation()
    {
        ListAnswers(new HashSet<string>(SpeechModelIds.All, StringComparer.Ordinal));

        await _service.StartAsync(CancellationToken.None);
        await UntilReadyAsync();

        _status.Current.ShouldBe(SpeechModelInstallState.Ready);
        await _client.DidNotReceiveWithAnyArgs().InstallAsync(default!, default!, default);
        _time.TimersCreated.ShouldBe(0);
    }

    [Test]
    public async Task With_speech_off_nothing_is_installed_and_it_looks_again_later()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.None };
        ListAnswers(new HashSet<string>(StringComparer.Ordinal));

        var firstWait = _time.NextTimerCreated();
        await _service.StartAsync(CancellationToken.None);
        await firstWait.WaitAsync(WaitLimit);
        _status.Current.ShouldBe(SpeechModelInstallState.NotNeeded);
        _listCalls.ShouldBe(0);

        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt };
        _time.Advance(TimeSpan.FromSeconds(SpeechModelInstallRules.RecheckWhileOffSeconds));
        await UntilReadyAsync();

        _status.Current.ShouldBe(SpeechModelInstallState.Ready);
        await _client.Received(SpeechModelIds.All.Count).InstallAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_model_another_app_is_installing_is_looked_at_again_after_a_short_wait_that_does_not_grow()
    {
        ListAnswers(
            new HashSet<string>([SpeechModelIds.Recognition], StringComparer.Ordinal),
            new HashSet<string>([SpeechModelIds.Recognition], StringComparer.Ordinal),
            new HashSet<string>(SpeechModelIds.All, StringComparer.Ordinal));
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(SpeechModelInstallOutcome.InProgress);

        var firstWait = _time.NextTimerCreated();
        await _service.StartAsync(CancellationToken.None);
        await firstWait.WaitAsync(WaitLimit);
        _status.Current.ShouldBe(SpeechModelInstallState.Installing);

        var secondWait = _time.NextTimerCreated();
        _time.Advance(TimeSpan.FromSeconds(SpeechModelInstallRules.RecheckWhileInProgressSeconds));
        await secondWait.WaitAsync(WaitLimit);
        _listCalls.ShouldBe(2);

        _time.Advance(TimeSpan.FromSeconds(SpeechModelInstallRules.RecheckWhileInProgressSeconds));
        await UntilReadyAsync();
        _listCalls.ShouldBe(3);
    }

    [Test]
    public async Task A_pass_that_throws_counts_as_failed_is_logged_by_type_only_and_is_tried_again()
    {
        _client.ListInstalledAsync(default!, default).ThrowsAsyncForAnyArgs(new InvalidOperationException(SecretMarker));

        var firstWait = _time.NextTimerCreated();
        await _service.StartAsync(CancellationToken.None);
        await firstWait.WaitAsync(WaitLimit);

        _status.Current.ShouldBe(SpeechModelInstallState.FailedWillRetry);
        _logs.Messages.ShouldContain(message => message.Contains(nameof(InvalidOperationException)));
        string.Join(Environment.NewLine, _logs.AllText).ShouldNotContain(SecretMarker);
        _service.ExecuteTask!.IsCompleted.ShouldBeFalse();
    }

    [Test]
    public async Task Stopping_the_application_while_it_waits_ends_it_quietly()
    {
        ListAnswers((IReadOnlySet<string>?)null);

        var firstWait = _time.NextTimerCreated();
        await _service.StartAsync(CancellationToken.None);
        await firstWait.WaitAsync(WaitLimit);
        await _service.StopAsync(CancellationToken.None);

        _service.ExecuteTask!.IsCompletedSuccessfully.ShouldBeTrue();
        _logs.ErrorCount.ShouldBe(0);
    }

    [TestCase(1, SpeechModelInstallRules.FirstRetrySeconds)]
    [TestCase(2, SpeechModelInstallRules.FirstRetrySeconds * 2)]
    [TestCase(3, SpeechModelInstallRules.FirstRetrySeconds * 4)]
    [TestCase(100, SpeechModelInstallRules.MaxRetrySeconds)]
    public void The_wait_after_failures_grows_up_to_its_limit(int failures, int expectedSeconds) =>
        SpeechModelInstallRules.RetryDelay(failures).ShouldBe(TimeSpan.FromSeconds(expectedSeconds));

    [TestCase(10 * 60, 10 * 60)]
    [TestCase(5, SpeechModelInstallRules.FirstRetrySeconds)]
    [TestCase(30 * 60 * 60, SpeechModelInstallRules.MaxRetryAfterSeconds)]
    public async Task A_busy_service_is_asked_again_after_its_retry_after_never_sooner_than_the_backoff_and_at_most_after_the_cap(
        int retryAfterSeconds, int expectedWaitSeconds)
    {
        ListAnswers(new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(SpeechModelIds.All, StringComparer.Ordinal));
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(_ =>
        {
            _hint.Offer(TimeSpan.FromSeconds(retryAfterSeconds));
            return SpeechModelInstallOutcome.ServiceError;
        });

        var firstWait = _time.NextTimerCreated();
        await _service.StartAsync(CancellationToken.None);
        await firstWait.WaitAsync(WaitLimit);
        _status.Current.ShouldBe(SpeechModelInstallState.FailedWillRetry);

        _time.Advance(TimeSpan.FromSeconds(expectedWaitSeconds - 1));
        await Task.Delay(TimeSpan.FromMilliseconds(50));
        _listCalls.ShouldBe(1);
        _time.Advance(TimeSpan.FromSeconds(1));
        await UntilReadyAsync();
        _listCalls.ShouldBe(2);
    }

    [Test]
    public void A_retry_after_lengthens_the_backoff_but_never_shortens_it_and_is_capped()
    {
        SpeechModelInstallRules.RetryDelay(1, null).ShouldBe(SpeechModelInstallRules.RetryDelay(1));
        SpeechModelInstallRules.RetryDelay(1, TimeSpan.FromSeconds(1)).ShouldBe(SpeechModelInstallRules.RetryDelay(1));
        SpeechModelInstallRules.RetryDelay(1, TimeSpan.FromMinutes(20)).ShouldBe(TimeSpan.FromMinutes(20));
        SpeechModelInstallRules.RetryDelay(1, TimeSpan.FromDays(3))
            .ShouldBe(TimeSpan.FromSeconds(SpeechModelInstallRules.MaxRetryAfterSeconds));
        SpeechModelInstallRules.RetryDelay(100, TimeSpan.FromSeconds(1))
            .ShouldBe(TimeSpan.FromSeconds(SpeechModelInstallRules.MaxRetrySeconds));
    }

    [Test]
    public async Task A_hint_left_from_an_earlier_pass_does_not_stretch_the_wait()
    {
        _hint.Offer(TimeSpan.FromHours(1));
        ListAnswers(null, new HashSet<string>(SpeechModelIds.All, StringComparer.Ordinal));

        var firstWait = _time.NextTimerCreated();
        await _service.StartAsync(CancellationToken.None);
        await firstWait.WaitAsync(WaitLimit);

        _time.Advance(TimeSpan.FromSeconds(SpeechModelInstallRules.FirstRetrySeconds));
        await UntilReadyAsync();
        _listCalls.ShouldBe(2);
    }

    [Test]
    public async Task Choosing_another_recognition_model_installs_it_at_once()
    {
        ListAnswers(new HashSet<string>(SpeechModelIds.All, StringComparer.Ordinal));
        await _service.StartAsync(CancellationToken.None);
        await UntilReadyAsync();

        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.Ribbon };
        _trigger.Request();
        await UntilAsync(() => _status.StateOf(SpeechModelIds.Ribbon) == SpeechModelInstallState.Ready);

        await _client.Received(1).InstallAsync(Arg.Any<string>(), SpeechModelIds.Ribbon, Arg.Any<CancellationToken>());
        _time.TimersCreated.ShouldBe(0);
    }

    [Test]
    public async Task A_request_during_a_running_pass_is_not_lost()
    {
        ListAnswers(new HashSet<string>(StringComparer.Ordinal));
        _client.InstallAsync(Arg.Any<string>(), SpeechModelIds.Recognition, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.Ribbon };
            _trigger.Request();
            return SpeechModelInstallOutcome.Installed;
        });

        await _service.StartAsync(CancellationToken.None);
        await UntilAsync(() => _status.StateOf(SpeechModelIds.Ribbon) == SpeechModelInstallState.Ready);

        _listCalls.ShouldBe(2);
    }

    [TestCase(SpeechModelInstallOutcome.NotAllowed, SpeechModelInstallState.NeedsAdminKey)]
    [TestCase(SpeechModelInstallOutcome.Refused, SpeechModelInstallState.Refused)]
    [TestCase(SpeechModelInstallOutcome.UnknownModel, SpeechModelInstallState.Refused)]
    public async Task After_a_refusal_it_only_looks_every_interval_whether_an_admin_installed_the_models_and_never_posts_by_time(
        SpeechModelInstallOutcome outcome, SpeechModelInstallState expected)
    {
        var interval = TimeSpan.FromMinutes(KcSpeechOptions.DefaultInstallRecheckMinutes);
        ListAnswers(
            new HashSet<string>(StringComparer.Ordinal),
            new HashSet<string>(StringComparer.Ordinal),
            new HashSet<string>(SpeechModelIds.All, StringComparer.Ordinal));
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(outcome);

        var firstWait = _time.NextTimerCreated();
        await _service.StartAsync(CancellationToken.None);
        await firstWait.WaitAsync(WaitLimit);
        _status.Current.ShouldBe(expected);
        var posted = _client.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(ILocalSpeechModelsClient.InstallAsync));

        var secondWait = _time.NextTimerCreated();
        _time.Advance(interval - TimeSpan.FromSeconds(1));
        await Task.Delay(TimeSpan.FromMilliseconds(50));
        _listCalls.ShouldBe(1);
        _time.Advance(TimeSpan.FromSeconds(1));
        await secondWait.WaitAsync(WaitLimit);
        _listCalls.ShouldBe(2);
        _status.Current.ShouldBe(expected);

        _time.Advance(interval);
        await UntilReadyAsync();
        _listCalls.ShouldBe(3);
        _client.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(ILocalSpeechModelsClient.InstallAsync)).ShouldBe(posted);
    }

    [TestCase(SpeechModelInstallOutcome.Refused, SpeechModelInstallState.Refused)]
    [TestCase(SpeechModelInstallOutcome.NotAllowed, SpeechModelInstallState.NeedsAdminKey)]
    public async Task A_recheck_whose_list_fails_keeps_the_refusal_and_looks_again_after_the_interval(
        SpeechModelInstallOutcome outcome, SpeechModelInstallState expected)
    {
        var interval = TimeSpan.FromMinutes(KcSpeechOptions.DefaultInstallRecheckMinutes);
        ListAnswers(new HashSet<string>(StringComparer.Ordinal), null, new HashSet<string>(SpeechModelIds.All, StringComparer.Ordinal));
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(outcome);

        var firstWait = _time.NextTimerCreated();
        await _service.StartAsync(CancellationToken.None);
        await firstWait.WaitAsync(WaitLimit);

        var secondWait = _time.NextTimerCreated();
        _time.Advance(interval);
        await secondWait.WaitAsync(WaitLimit);
        _listCalls.ShouldBe(2);
        _status.Current.ShouldBe(expected);

        _time.Advance(interval);
        await UntilReadyAsync();
    }

    [Test]
    public async Task A_request_during_the_wait_after_a_refusal_runs_a_full_pass_that_posts_again()
    {
        ListAnswers(new HashSet<string>(StringComparer.Ordinal));
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(SpeechModelInstallOutcome.Refused);

        var firstWait = _time.NextTimerCreated();
        await _service.StartAsync(CancellationToken.None);
        await firstWait.WaitAsync(WaitLimit);
        await _client.Received(1).InstallAsync(Arg.Any<string>(), SpeechModelIds.Recognition, Arg.Any<CancellationToken>());

        _trigger.Request();
        await UntilAsync(() => _listCalls == 2);
        await UntilAsync(() => _client.ReceivedCalls().Count(call => call.GetArguments().Contains(SpeechModelIds.Recognition)) == 2);
    }

    [Test]
    public async Task The_interval_of_the_recheck_comes_from_the_options_and_is_at_least_a_minute()
    {
        new KcSpeechOptions().InstallRecheckInterval.ShouldBe(TimeSpan.FromMinutes(10));
        _options.Value.Speech.InstallRecheckInterval = TimeSpan.FromMinutes(3);
        ListAnswers(new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(SpeechModelIds.All, StringComparer.Ordinal));
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs(SpeechModelInstallOutcome.NotAllowed);

        var firstWait = _time.NextTimerCreated();
        await _service.StartAsync(CancellationToken.None);
        await firstWait.WaitAsync(WaitLimit);
        _time.Advance(TimeSpan.FromMinutes(3));
        await UntilReadyAsync();

        new KcSpeechOptions { InstallRecheckInterval = TimeSpan.FromMilliseconds(1) }.EffectiveInstallRecheckInterval
            .ShouldBe(TimeSpan.FromMinutes(1));
    }

    [Test]
    public async Task A_request_cuts_the_wait_after_a_failure_short()
    {
        ListAnswers(null, new HashSet<string>(SpeechModelIds.All, StringComparer.Ordinal));
        var firstWait = _time.NextTimerCreated();
        await _service.StartAsync(CancellationToken.None);
        await firstWait.WaitAsync(WaitLimit);

        _trigger.Request();

        await UntilReadyAsync();
        _listCalls.ShouldBe(2);
    }

    private Task UntilReadyAsync() => UntilAsync(() => _status.Current == SpeechModelInstallState.Ready);

    private static async Task UntilAsync(Func<bool> reached)
    {
        using var limit = new CancellationTokenSource(WaitLimit);
        while (!reached())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(5), limit.Token);
        }
    }

    private void ListAnswers(params IReadOnlySet<string>?[] answers)
    {
        var queue = new Queue<IReadOnlySet<string>?>(answers);
        _client.ListInstalledAsync(default!, default).ReturnsForAnyArgs(_ =>
        {
            Interlocked.Increment(ref _listCalls);
            return queue.Count > 1 ? queue.Dequeue() : queue.Peek();
        });
    }
}
