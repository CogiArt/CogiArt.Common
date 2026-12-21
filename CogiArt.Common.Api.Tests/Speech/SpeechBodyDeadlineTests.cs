// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Cleanup;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// A speech service that sends its headers and then stalls the body does not hang a call: a transcription of the local speech service
/// ends as unreachable at its own time limit (the limit covers the answer), and a completion of the local cleanup service ends at the
/// caller's limit (the shared budget of the speech steps), through the real named clients.
/// </summary>
[TestFixture]
public class SpeechBodyDeadlineTests
{
    private const string StalledJsonBody =
        "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: 100\r\n\r\n{\"text\":";
    private const string Language = "de";
    private const string Model = "deadline-model";
    private static readonly TimeSpan CallerBudget = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ClientReadsHeaders = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(10);

    [Test]
    public async Task A_transcription_with_a_stalled_answer_ends_as_unreachable_at_its_time_limit()
    {
        using var server = new LoopbackHttpServer();
        var served = server.ServeAsync(StalledJsonBody, holdOpen: true);
        using var services = new ServiceCollection().AddLocalSttHttpClient().BuildServiceProvider();
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var client = new LocalSttClient(services.GetRequiredService<IHttpClientFactory>(), NullLogger<LocalSttClient>.Instance, time);

        var call = client.TranscribeAsync(server.BaseUrl, TestWav.Pcm16Mono(), Language, Model, CancellationToken.None);
        await served.WaitAsync(TestTimeout);
        await Task.Delay(ClientReadsHeaders);
        call.IsCompleted.ShouldBeFalse();
        time.Advance(TimeSpan.FromSeconds(SpeechRules.TranscribeTimeoutSeconds));

        (await call.WaitAsync(TestTimeout)).Failure.ShouldBe(SpeechFailureKind.Unreachable);
    }

    [Test]
    public async Task A_cleanup_completion_with_a_stalled_answer_ends_at_the_caller_budget()
    {
        using var server = new LoopbackHttpServer();
        var served = server.ServeAsync(StalledJsonBody, holdOpen: true);
        using var services = new ServiceCollection().AddLocalCleanupHttpClient().BuildServiceProvider();
        var client = new LocalCleanupClient(
            services.GetRequiredService<IHttpClientFactory>(), NullLogger<LocalCleanupClient>.Instance, TimeProvider.System);
        using var budget = new CancellationTokenSource(CallerBudget);

        await Should.ThrowAsync<OperationCanceledException>(() => client
            .CompleteAsync(server.BaseUrl, new SpeechCleanupRequest(Model, "system", "user", 1, 0), budget.Token)
            .WaitAsync(TestTimeout));
        await served.WaitAsync(TestTimeout);
    }
}
