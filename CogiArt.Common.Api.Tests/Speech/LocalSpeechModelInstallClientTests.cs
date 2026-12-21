// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Tests.Testing;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// The installation of one model on the local speech service: one POST of <c>v1/models/{id}</c> (the id escaped) without a body;
/// 200 and 201 mean installed, 409 in progress, 401 and 403 not allowed (a client key of a shared service), 404 an unknown model, a
/// 5xx, 408 and 429 a service error (tried again, its Retry-After handed on), any other status (a redirect included, it is not followed) refused, no answer or an answer after 45 minutes unreachable; a cancelled
/// caller gets the cancellation; the log names the model id and the status code or exception type, never the address or the
/// service's own words.
/// </summary>
[TestFixture]
public class LocalSpeechModelInstallClientTests
{
    private const string BaseUrl = "https://stt.example.org:8443/base/";
    private const string EngineWords = "engine-words-never-logged-5c7e";

    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    private ManualTimeProvider _time = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _time = new ManualTimeProvider(Now);
        _logs = new LogCapture();
    }

    [Test]
    public async Task The_model_is_installed_by_one_post_of_its_route_without_a_body()
    {
        var service = Service(_ => Answer(HttpStatusCode.Created));

        var outcome = await ClientFor(service).InstallAsync(BaseUrl, SpeechModelIds.Voice, CancellationToken.None);

        outcome.ShouldBe(SpeechModelInstallOutcome.Installed);
        var request = service.Requests.Single();
        request.Method.ShouldBe(HttpMethod.Post);
        request.Uri.ShouldBe(new Uri(BaseUrl + "v1/models/" + SpeechModelIds.Voice));
        request.ContentType.ShouldBeNull();
        request.HeaderNames.ShouldNotContain("Origin");
    }

    [Test]
    public async Task The_id_is_escaped_in_the_route()
    {
        var service = Service(_ => Answer(HttpStatusCode.OK));

        await ClientFor(service).InstallAsync(BaseUrl, "a/b c", CancellationToken.None);

        service.Requests.Single().Uri.AbsolutePath.ShouldBe("/base/v1/models/a%2Fb%20c");
    }

    [TestCase(HttpStatusCode.OK, SpeechModelInstallOutcome.Installed)]
    [TestCase(HttpStatusCode.Created, SpeechModelInstallOutcome.Installed)]
    [TestCase(HttpStatusCode.Conflict, SpeechModelInstallOutcome.InProgress)]
    [TestCase(HttpStatusCode.Unauthorized, SpeechModelInstallOutcome.NotAllowed)]
    [TestCase(HttpStatusCode.Forbidden, SpeechModelInstallOutcome.NotAllowed)]
    [TestCase(HttpStatusCode.NotFound, SpeechModelInstallOutcome.UnknownModel)]
    [TestCase(HttpStatusCode.BadGateway, SpeechModelInstallOutcome.ServiceError)]
    [TestCase(HttpStatusCode.ServiceUnavailable, SpeechModelInstallOutcome.ServiceError)]
    [TestCase(HttpStatusCode.InternalServerError, SpeechModelInstallOutcome.ServiceError)]
    [TestCase(HttpStatusCode.RequestTimeout, SpeechModelInstallOutcome.ServiceError)]
    [TestCase(HttpStatusCode.TooManyRequests, SpeechModelInstallOutcome.ServiceError)]
    [TestCase(HttpStatusCode.BadRequest, SpeechModelInstallOutcome.Refused)]
    [TestCase(HttpStatusCode.Redirect, SpeechModelInstallOutcome.Refused)]
    public async Task Each_answer_has_its_outcome_and_the_log_names_only_the_id_and_the_status(HttpStatusCode status, SpeechModelInstallOutcome expected)
    {
        var outcome = await ClientFor(Service(_ => Answer(status))).InstallAsync(BaseUrl, SpeechModelIds.Ribbon, CancellationToken.None);

        outcome.ShouldBe(expected);
        var logged = string.Join(Environment.NewLine, _logs.AllText);
        logged.ShouldNotContain(EngineWords);
        logged.ShouldNotContain(BaseUrl);
        if (expected != SpeechModelInstallOutcome.Installed)
        {
            logged.ShouldContain(SpeechModelIds.Ribbon);
            logged.ShouldContain(((int)status).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    [TestCase(HttpStatusCode.TooManyRequests)]
    [TestCase(HttpStatusCode.RequestTimeout)]
    [TestCase(HttpStatusCode.ServiceUnavailable)]
    public async Task A_retry_after_in_seconds_is_passed_on_as_the_wait_before_the_next_try(HttpStatusCode status)
    {
        var hint = new SpeechModelInstallRetryHint();
        var service = Service(_ => WithRetryAfter(Answer(status), response => response.Headers.RetryAfter = new(TimeSpan.FromSeconds(120))));

        await ClientFor(service, hint).InstallAsync(BaseUrl, SpeechModelIds.Voice, CancellationToken.None);

        hint.Take().ShouldBe(TimeSpan.FromSeconds(120));
        hint.Take().ShouldBeNull();
    }

    [Test]
    public async Task A_retry_after_as_a_date_is_measured_from_now()
    {
        var hint = new SpeechModelInstallRetryHint();
        var service = Service(_ => WithRetryAfter(
            Answer(HttpStatusCode.TooManyRequests), response => response.Headers.RetryAfter = new(Now.AddMinutes(7))));

        await ClientFor(service, hint).InstallAsync(BaseUrl, SpeechModelIds.Voice, CancellationToken.None);

        hint.Take().ShouldBe(TimeSpan.FromMinutes(7));
    }

    [Test]
    public async Task Without_retry_after_or_with_a_date_in_the_past_nothing_is_passed_on()
    {
        var hint = new SpeechModelInstallRetryHint();
        await ClientFor(Service(_ => Answer(HttpStatusCode.TooManyRequests)), hint)
            .InstallAsync(BaseUrl, SpeechModelIds.Voice, CancellationToken.None);
        hint.Take().ShouldBeNull();

        var past = Service(_ => WithRetryAfter(
            Answer(HttpStatusCode.TooManyRequests), response => response.Headers.RetryAfter = new(Now.AddMinutes(-1))));
        await ClientFor(past, hint).InstallAsync(BaseUrl, SpeechModelIds.Voice, CancellationToken.None);
        hint.Take().ShouldBeNull();
    }

    [Test]
    public async Task A_retry_after_on_an_answer_that_is_not_tried_again_is_ignored()
    {
        var hint = new SpeechModelInstallRetryHint();
        var service = Service(_ => WithRetryAfter(Answer(HttpStatusCode.NotFound), response => response.Headers.RetryAfter = new(TimeSpan.FromSeconds(120))));

        await ClientFor(service, hint).InstallAsync(BaseUrl, SpeechModelIds.Voice, CancellationToken.None);

        hint.Take().ShouldBeNull();
    }

    [Test]
    public async Task No_answer_is_unreachable_and_only_its_type_is_logged()
    {
        var service = Service(_ => throw new HttpRequestException(EngineWords + BaseUrl));

        (await ClientFor(service).InstallAsync(BaseUrl, SpeechModelIds.Voice, CancellationToken.None))
            .ShouldBe(SpeechModelInstallOutcome.Unreachable);

        var logged = string.Join(Environment.NewLine, _logs.AllText);
        logged.ShouldContain(nameof(HttpRequestException));
        logged.ShouldContain(SpeechModelIds.Voice);
        logged.ShouldNotContain(EngineWords);
        logged.ShouldNotContain(BaseUrl);
    }

    [Test]
    public async Task An_installation_that_takes_longer_than_its_limit_is_unreachable()
    {
        var hanging = Hanging();
        var timerCreated = _time.NextTimerCreated();

        var call = ClientFor(hanging).InstallAsync(BaseUrl, SpeechModelIds.Voice, CancellationToken.None);
        await timerCreated.WaitAsync(TimeSpan.FromSeconds(10));
        _time.Advance(TimeSpan.FromMinutes(SpeechModelInstallRules.InstallTimeoutMinutes) - TimeSpan.FromSeconds(1));
        call.IsCompleted.ShouldBeFalse();
        _time.Advance(TimeSpan.FromSeconds(1));

        (await call.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBe(SpeechModelInstallOutcome.Unreachable);
    }

    [Test]
    public async Task A_caller_that_cancels_gets_the_cancellation()
    {
        using var cancel = new CancellationTokenSource();

        var call = ClientFor(Hanging()).InstallAsync(BaseUrl, SpeechModelIds.Voice, cancel.Token);
        await cancel.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => call);
    }

    private static FakeLocalSttService Hanging() => new(async (_, token) =>
    {
        await Task.Delay(Timeout.Infinite, token);
        return new HttpResponseMessage(HttpStatusCode.OK);
    });

    private static FakeLocalSttService Service(Func<CapturedSttRequest, HttpResponseMessage> respond) =>
        new((captured, _) => Task.FromResult(respond(captured)));

    private static HttpResponseMessage Answer(HttpStatusCode status) =>
        new(status) { Content = new StringContent("{\"error\":{\"message\":\"" + EngineWords + "\"}}", Encoding.UTF8, "application/json") };

    private static HttpResponseMessage WithRetryAfter(HttpResponseMessage response, Action<HttpResponseMessage> set)
    {
        set(response);
        return response;
    }

    private LocalSttClient ClientFor(FakeLocalSttService service, SpeechModelInstallRetryHint? hint = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(LocalSttContract.HttpClientName)
            .Returns(_ => new HttpClient(service, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan });
        return new LocalSttClient(factory, new CapturingLogger<LocalSttClient>(_logs), _time, hint);
    }
}
