// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Sync;
using CogiArt.Common.Api.Llm.Usage;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>What the counting wrapper notes for a call.</summary>
[TestFixture]
public class CountingLlmProviderTests
{
    private static readonly DateOnly Day = new(2026, 12, 30);

    private ILLMProvider _inner = null!;
    private RecordingCallRecorder _recorder = null!;
    private SettableClockTimeProvider _time = null!;
    private ILLMProvider _provider = null!;

    [SetUp]
    public void SetUp()
    {
        _inner = Substitute.For<ILLMProvider>();
        _recorder = new RecordingCallRecorder();
        _time = new SettableClockTimeProvider(Local(new TimeOnly(12, 0)));
        _provider = new CountingLlmProvider(_inner, _recorder, _time, NullLogger.Instance);
    }

    [Test]
    public async Task Reported_tokens_count_with_cache_as_input_and_reasoning_as_output()
    {
        Answers(new LLMProviderResponse
        {
            Usage = new LLMUsage { InputTokens = 10, CacheCreationInputTokens = 2, CacheReadInputTokens = 3, OutputTokens = 4 },
            ReasoningTokens = 5,
        });

        await _provider.ProcessAsync(Request());

        _recorder.Calls.ShouldHaveSingleItem().ShouldBe(new LlmCallRecord(Today, 15, 9, false, false));
    }

    [Test]
    public async Task An_answer_without_usage_is_estimated_from_request_and_answer()
    {
        Answers(new LLMProviderResponse { Content = "abcdef" });

        await _provider.ProcessAsync(Request());

        _recorder.Calls.ShouldHaveSingleItem().ShouldBe(new LlmCallRecord(Today, 3, 2, false, true));
    }

    [Test]
    public async Task A_failed_answer_counts_as_failed_and_estimated()
    {
        Answers(new LLMProviderResponse { Success = false, Error = "x" });

        await _provider.ProcessAsync(Request());

        _recorder.Calls.ShouldHaveSingleItem().ShouldBe(new LlmCallRecord(Today, 3, 0, true, true));
    }

    [Test]
    public async Task A_cancelled_call_is_counted_and_keeps_its_own_exception()
    {
        var thrown = new OperationCanceledException("caller");
        _inner.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>()).Returns(Task.FromException<LLMProviderResponse>(thrown));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        Exception? caught = null;
        try
        {
            await _provider.ProcessAsync(Request(), cancelled.Token);
        }
        catch (OperationCanceledException exception)
        {
            caught = exception;
        }

        caught.ShouldBeSameAs(thrown);
        _recorder.Calls.ShouldHaveSingleItem().ShouldBe(new LlmCallRecord(Today, 3, 0, true, true));
    }

    [Test]
    public async Task A_call_that_ends_after_midnight_counts_on_the_day_it_was_made()
    {
        _time.Wall = Local(new TimeOnly(23, 59, 59));
        var expected = Today;
        _inner.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _time.Pass(TimeSpan.FromSeconds(5));
            return new LLMProviderResponse();
        });

        await _provider.ProcessAsync(Request());

        _recorder.Calls.ShouldHaveSingleItem().Day.ShouldBe(expected);
        Today.ShouldBe(expected.AddDays(1));
    }

    [Test]
    public async Task A_stream_counts_once_as_an_estimate()
    {
        _inner.ProcessStreamAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>()).Returns(Tokens("abc", "def"));

        await foreach (var _ in _provider.ProcessStreamAsync(Request()))
        {
        }

        _recorder.Calls.ShouldHaveSingleItem().ShouldBe(new LlmCallRecord(Today, 3, 2, false, true));
    }

    [Test]
    public void A_client_that_cannot_stream_refuses_at_the_call_and_nothing_is_counted()
    {
        _inner.ProcessStreamAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ => throw new NotSupportedException());

        Should.Throw<NotSupportedException>(() => _provider.ProcessStreamAsync(Request()));

        _recorder.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task A_model_test_counts_once_as_an_estimate()
    {
        _inner.TestModelAsync(Arg.Any<string>(), Arg.Any<string?>())
            .Returns(new LLMModelTestResult("m", "m", false, "no", 1));

        await _provider.TestModelAsync("m");

        _recorder.Calls.ShouldHaveSingleItem().ShouldBe(new LlmCallRecord(
            Today, LlmModelSyncLimits.EstimatedTestInputTokens, LlmModelSyncLimits.TestMaxOutputTokens, true, true));
    }

    private static DateTimeOffset Local(TimeOnly time)
    {
        var wall = Day.ToDateTime(time);
        return new DateTimeOffset(wall, TimeZoneInfo.Local.GetUtcOffset(wall)).ToUniversalTime();
    }

    [Test]
    public async Task An_answer_that_cannot_be_measured_still_reaches_the_caller()
    {
        var answer = new LLMProviderResponse { Content = null! };
        Answers(answer);

        (await _provider.ProcessAsync(Request())).ShouldBeSameAs(answer);
    }

    [Test]
    public async Task A_request_that_cannot_be_measured_keeps_the_original_exception()
    {
        var thrown = new HttpRequestException("original");
        _inner.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<LLMProviderResponse>(thrown));
        var loop = new Dictionary<string, object>();
        loop["self"] = loop;
        var request = Request();
        request.AvailableFunctions.Add(new LLMFunction { Name = "f", Parameters = loop });

        Exception? caught = null;
        try
        {
            await _provider.ProcessAsync(request);
        }
        catch (Exception exception)
        {
            caught = exception;
        }

        caught.ShouldBeSameAs(thrown);
    }

    private DateOnly Today => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

    private static LLMProviderRequest Request() => new() { SystemPrompt = "abcd", Message = "efgh" };

    private void Answers(LLMProviderResponse response) =>
        _inner.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>()).Returns(response);

    private static async IAsyncEnumerable<string> Tokens(params string[] tokens)
    {
        foreach (var token in tokens)
        {
            await Task.Yield();
            yield return token;
        }
    }
}
