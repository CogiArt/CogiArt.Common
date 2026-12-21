// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Tests.Testing;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// The list of the models of the local speech service: a GET of <c>v1/models</c> read for its ids (null for an error status, an
/// unusable answer, no answer or an answer after its time limit); a cancelled caller gets the cancellation; the log never names the
/// address or the service's own words. Installing is covered by <see cref="LocalSpeechModelInstallClientTests"/>.
/// </summary>
[TestFixture]
public class LocalSpeechModelsClientTests
{
    private const string BaseUrl = "https://stt.example.org:8443/base/";
    private const string EngineWords = "engine-words-never-logged-91d0";

    private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    private ManualTimeProvider _time = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _time = new ManualTimeProvider(Now);
        _logs = new LogCapture();
    }

    [Test]
    public async Task The_list_is_read_for_its_ids()
    {
        var service = Service(_ => Json(HttpStatusCode.OK, "{\"object\":\"list\",\"data\":[{\"id\":\"" + SpeechModelIds.Voice + "\"}]}"));

        var ids = await ClientFor(service).ListInstalledAsync(BaseUrl, CancellationToken.None);

        ids.ShouldNotBeNull();
        ids.ShouldBe([SpeechModelIds.Voice]);
        var request = service.Requests.Single();
        request.Method.ShouldBe(HttpMethod.Get);
        request.Uri.ShouldBe(new Uri(BaseUrl + "v1/models"));
    }

    [Test]
    public async Task An_empty_list_is_an_empty_set()
    {
        var ids = await ClientFor(Service(_ => Json(HttpStatusCode.OK, "{\"data\":[]}"))).ListInstalledAsync(BaseUrl, CancellationToken.None);

        ids.ShouldNotBeNull();
        ids.ShouldBeEmpty();
    }

    [TestCase(HttpStatusCode.Unauthorized, "{\"data\":[]}")]
    [TestCase(HttpStatusCode.OK, "no json " + EngineWords)]
    [TestCase(HttpStatusCode.OK, "{\"data\":\"x\"}")]
    [TestCase(HttpStatusCode.OK, "[1,2]")]
    public async Task An_error_or_an_unusable_list_is_null(HttpStatusCode status, string body)
    {
        (await ClientFor(Service(_ => Json(status, body))).ListInstalledAsync(BaseUrl, CancellationToken.None)).ShouldBeNull();

        string.Join(Environment.NewLine, _logs.AllText).ShouldNotContain(EngineWords);
    }

    [Test]
    public async Task A_list_that_is_too_big_is_null()
    {
        var padded = "{\"data\":[],\"pad\":\"" + new string('x', SpeechRules.MaxModelsAnswerBytes) + "\"}";

        (await ClientFor(Service(_ => Json(HttpStatusCode.OK, padded))).ListInstalledAsync(BaseUrl, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task No_answer_to_the_list_is_null_and_only_its_type_is_logged()
    {
        var service = Service(_ => throw new HttpRequestException(EngineWords + BaseUrl));

        (await ClientFor(service).ListInstalledAsync(BaseUrl, CancellationToken.None)).ShouldBeNull();

        var logged = string.Join(Environment.NewLine, _logs.AllText);
        logged.ShouldContain(nameof(HttpRequestException));
        logged.ShouldNotContain(EngineWords);
        logged.ShouldNotContain(BaseUrl);
    }

    [Test]
    public async Task A_caller_that_cancels_the_list_gets_the_cancellation()
    {
        using var cancel = new CancellationTokenSource();
        var hanging = new FakeLocalSttService(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        var call = ClientFor(hanging).ListInstalledAsync(BaseUrl, cancel.Token);
        await cancel.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => call);
    }

    [Test]
    public async Task A_list_that_takes_longer_than_its_limit_is_null()
    {
        var hanging = new FakeLocalSttService(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var timerCreated = _time.NextTimerCreated();

        var call = ClientFor(hanging).ListInstalledAsync(BaseUrl, CancellationToken.None);
        await timerCreated.WaitAsync(TimeSpan.FromSeconds(10));
        _time.Advance(TimeSpan.FromSeconds(SpeechRules.ModelsTimeoutSeconds));

        (await call.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBeNull();
    }

    private static FakeLocalSttService Service(Func<CapturedSttRequest, HttpResponseMessage> respond) =>
        new((captured, _) => Task.FromResult(respond(captured)));

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private LocalSttClient ClientFor(FakeLocalSttService service)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(LocalSttContract.HttpClientName)
            .Returns(_ => new HttpClient(service, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan });
        return new LocalSttClient(factory, new CapturingLogger<LocalSttClient>(_logs), _time);
    }
}
