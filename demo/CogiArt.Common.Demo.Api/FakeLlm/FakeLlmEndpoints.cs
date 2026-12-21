// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using CogiArt.Common.Api.Llm.Sync;
using CogiArt.Common.Demo.Api.FakeStt;

namespace CogiArt.Common.Demo.Api.FakeLlm;

/// <summary>
/// A stand-in for an OpenAI-compatible language-model provider below <c>/fake-llm/v1/</c>, so the demo shows the AI settings without a
/// key or an outside call: <c>GET models</c> lists <see cref="ModelIds"/> (one quick model and two that look like reasoning models), and
/// <c>POST chat/completions</c> answers the test call of the model update with "ok" and any other text as a corrected sentence (capital
/// letter and full stop; of a speech request only its transcript line, and without filler words when the system text asks to remove
/// them), in the shape of an OpenAI completion. Every request must carry a bearer key; any key is accepted, and no
/// key, prompt or answer is written to a log.
/// </summary>
public static class FakeLlmEndpoints
{
    public const string Prefix = "/fake-llm/v1";
    public static readonly string[] ModelIds = ["fake-chat", "o3-mini", "deepseek-reasoner"];

    private const string BearerPrefix = "Bearer ";
    private const string TestAnswer = "ok";
    private const string UserRole = "user";
    private const string SystemRole = "system";
    private const string TranscriptLine = "transcript:";
    private const string SmoothingMarker = "filler";
    private const char LineBreak = '\n';
    private const string StopReason = "stop";
    private const string FullStop = ".";
    private const int CharsPerToken = 3;

    public static IEndpointRouteBuilder MapFakeLlm(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup(Prefix);
        group.MapGet("models", (HttpRequest request) => HasBearer(request)
            ? Results.Json(new { @object = "list", data = ModelIds.Select(id => new { id, @object = "model" }) })
            : Results.Unauthorized());
        group.MapPost("chat/completions", CompleteAsync);
        return routes;
    }

    private static async Task<IResult> CompleteAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (!HasBearer(request))
        {
            return Results.Unauthorized();
        }

        using var body = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        var model = body.RootElement.TryGetProperty("model", out var modelElement) ? modelElement.GetString() : null;
        var user = body.RootElement.GetProperty("messages").EnumerateArray()
            .Where(message => message.GetProperty("role").GetString() == UserRole)
            .Select(message => message.GetProperty("content").GetString() ?? string.Empty)
            .LastOrDefault() ?? string.Empty;
        var system = body.RootElement.GetProperty("messages").EnumerateArray()
            .Where(message => message.GetProperty("role").GetString() == SystemRole)
            .Select(message => message.GetProperty("content").GetString() ?? string.Empty)
            .FirstOrDefault() ?? string.Empty;
        var answer = user == LlmModelSyncLimits.TestPrompt ? TestAnswer : Corrected(Transcript(user), Smooths(system));
        return Results.Json(new
        {
            id = "fake-completion",
            @object = "chat.completion",
            model,
            choices = new[] { new { index = 0, message = new { role = "assistant", content = answer }, finish_reason = StopReason } },
            usage = new { prompt_tokens = Tokens(user.Length), completion_tokens = Tokens(answer.Length), total_tokens = Tokens(user.Length) + Tokens(answer.Length) },
        });
    }

    private static bool HasBearer(HttpRequest request) =>
        request.Headers.Authorization.ToString() is { Length: > 0 } header
        && header.StartsWith(BearerPrefix, StringComparison.Ordinal)
        && header.Length > BearerPrefix.Length;

    private static string Transcript(string message)
    {
        var lines = message.Split(LineBreak);
        var marker = Array.LastIndexOf(lines, TranscriptLine);
        return marker < 0 ? message : string.Join(LineBreak, lines.Skip(marker + 1));
    }

    private static bool Smooths(string system) => system.Contains(SmoothingMarker, StringComparison.OrdinalIgnoreCase);

    private static string Corrected(string text, bool smooth)
    {
        var trimmed = (smooth ? DemoFillers.Drop(text) : text).Trim();
        if (trimmed.Length == 0)
        {
            return trimmed;
        }

        var capital = char.ToUpper(trimmed[0], CultureInfo.InvariantCulture) + trimmed[1..];
        return capital.EndsWith(FullStop, StringComparison.Ordinal) ? capital : capital + FullStop;
    }

    private static int Tokens(int chars) => Math.Max(1, (chars + CharsPerToken - 1) / CharsPerToken);
}
