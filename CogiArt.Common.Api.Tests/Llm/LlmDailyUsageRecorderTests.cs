// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Usage;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>Counting never fails a call and delays it at most by its own time limit.</summary>
[TestFixture]
public class LlmDailyUsageRecorderTests
{
    private static readonly TimeSpan ShortLimit = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan Margin = TimeSpan.FromSeconds(5);
    private static readonly LlmCallRecord Call = new(new DateOnly(2026, 12, 30), 1, 2, false, false);

    private ScriptedDailyUsageStore _store = null!;
    private LogCapture _logs = null!;
    private ServiceProvider _services = null!;
    private LlmDailyUsageRecorder _recorder = null!;

    [SetUp]
    public void SetUp()
    {
        _store = new ScriptedDailyUsageStore();
        _logs = new LogCapture();
        _services = new ServiceCollection().AddScoped<ILlmDailyUsageStore>(_ => _store).BuildServiceProvider();
        _recorder = new LlmDailyUsageRecorder(
            _services.GetRequiredService<IServiceScopeFactory>(), new CapturingLogger<LlmDailyUsageRecorder>(_logs))
        {
            WriteLimit = ShortLimit,
        };
    }

    [TearDown]
    public async Task TearDown() => await _services.DisposeAsync();

    [Test]
    public void The_time_limit_of_an_app_is_two_seconds() =>
        LlmDailyUsageLimits.WriteLimit.ShouldBe(TimeSpan.FromSeconds(2));

    [Test]
    public async Task A_store_that_throws_is_logged_without_its_words()
    {
        _store.OnAdd = () => throw new InvalidOperationException("secret-content");

        await _recorder.RecordAsync(Call);

        var entry = _logs.Entries.ShouldHaveSingleItem();
        entry.Message.ShouldContain(nameof(InvalidOperationException));
        entry.Message.ShouldNotContain("secret-content");
        entry.ExceptionText.ShouldBeNull();
    }

    [Test]
    public async Task A_store_that_hangs_does_not_hold_the_answer_longer_than_the_limit()
    {
        var never = new TaskCompletionSource();
        _store.OnAdd = () => never.Task;
        var inner = Substitute.For<ILLMProvider>();
        var answer = new LLMProviderResponse { Content = "hi" };
        inner.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>()).Returns(answer);
        var watch = Stopwatch.StartNew();

        var response = await new CountingLlmProvider(inner, _recorder, TimeProvider.System, NullLogger.Instance)
            .ProcessAsync(new LLMProviderRequest()).WaitAsync(Margin);

        response.ShouldBeSameAs(answer);
        watch.Elapsed.ShouldBeLessThan(Margin);
        _logs.Entries.ShouldHaveSingleItem().Message.ShouldContain(nameof(TimeoutException));
        never.SetResult();
    }

    [Test]
    public async Task A_store_that_hangs_without_yielding_does_not_hold_the_call_either()
    {
        using var release = new ManualResetEventSlim();
        _store.OnAdd = () =>
        {
            release.Wait();
            return Task.CompletedTask;
        };

        await Task.Run(() => _recorder.RecordAsync(Call)).WaitAsync(Margin);

        release.Set();
    }
}
