// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using CogiArt.Common.Api.Speech.Settings;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// Stands in for the local speech service behind the HTTP client: copies every request (headers and the parts of a multipart body)
/// (a JSON body as text) before the client disposes its content, then answers what the test's function returns.
/// <see cref="LikeTheService"/> answers like Klacks.Stt itself: <c>POST v1/audio/speech</c> with <see cref="SpokenWav"/>,
/// <c>GET v1/models</c> with the recognition and the voice model, and a transcription with <see cref="Transcript"/>.
/// </summary>
/// <param name="respond">Builds the answer to one captured request; may throw or wait for the token</param>
internal sealed class FakeLocalSttService(Func<CapturedSttRequest, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    internal const string Transcript = "Guten Tag";
    private const string SpeechRoute = "/v1/audio/speech";
    private const string ModelsRoute = "/v1/models";

    internal static readonly byte[] SpokenWav = TestWav.Pcm16Mono(marker: "spoken-wav-3f");

    private readonly Lock _gate = new();
    private readonly List<CapturedSttRequest> _requests = [];

    internal IReadOnlyList<CapturedSttRequest> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    internal static FakeLocalSttService LikeTheService() =>
        new((request, _) => Task.FromResult(AnswerLikeTheService(request)));

    internal void Clear()
    {
        lock (_gate)
        {
            _requests.Clear();
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var captured = await CaptureAsync(request, cancellationToken);
        lock (_gate)
        {
            _requests.Add(captured);
        }

        return await respond(captured, cancellationToken);
    }

    private static HttpResponseMessage AnswerLikeTheService(CapturedSttRequest request)
    {
        var path = request.Uri.AbsolutePath;
        if (path.EndsWith(SpeechRoute, StringComparison.Ordinal))
        {
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(SpokenWav) };
        }

        var body = path.EndsWith(ModelsRoute, StringComparison.Ordinal)
            ? $"{{\"data\":[{{\"id\":\"{SpeechModelIds.Recognition}\"}},{{\"id\":\"{SpeechModelIds.Voice}\"}}]}}"
            : $"{{\"text\":\"{Transcript}\"}}";
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }

    private static async Task<CapturedSttRequest> CaptureAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var headerNames = request.Headers.Select(header => header.Key)
            .Concat(request.Content?.Headers.Select(header => header.Key) ?? [])
            .ToList();
        var contentType = request.Content?.Headers.ContentType?.ToString();
        var parts = new List<CapturedSttPart>();
        string? jsonBody = null;
        if (request.Content is not null && request.Content.Headers.ContentType?.MediaType == "application/json")
        {
            jsonBody = await request.Content.ReadAsStringAsync(cancellationToken);
        }

        if (request.Content is not null && request.Content.Headers.ContentType?.MediaType == "multipart/form-data")
        {
            var boundary = HeaderUtilities.RemoveQuotes(MediaTypeHeaderValue.Parse(contentType).Boundary).Value!;
            await using var body = await request.Content.ReadAsStreamAsync(cancellationToken);
            var reader = new MultipartReader(boundary, body);
            while (await reader.ReadNextSectionAsync(cancellationToken) is { } section)
            {
                var disposition = ContentDispositionHeaderValue.Parse(section.ContentDisposition);
                using var bytes = new MemoryStream();
                await section.Body.CopyToAsync(bytes, cancellationToken);
                parts.Add(new CapturedSttPart(
                    HeaderUtilities.RemoveQuotes(disposition.Name).Value!,
                    HeaderUtilities.RemoveQuotes(disposition.FileName).Value,
                    section.ContentType,
                    bytes.ToArray()));
            }
        }

        return new CapturedSttRequest(
            request.Method, request.RequestUri!, headerNames, request.Headers.Authorization?.ToString(), contentType, parts, jsonBody);
    }
}
