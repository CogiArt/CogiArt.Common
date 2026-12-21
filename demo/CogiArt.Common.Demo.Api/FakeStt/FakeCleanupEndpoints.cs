// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;

namespace CogiArt.Common.Demo.Api.FakeStt;

/// <summary>
/// A stand-in for the local cleanup service (llama.cpp <c>llama-server</c>) below <c>/fake-cleanup/</c>: <c>GET health</c> answers
/// 200, and <c>POST v1/chat/completions</c> takes the transcript out of the transcript tags of the user message, removes the German
/// fillers "äh" and "ähm" and answers it in the shape of an OpenAI-compatible completion (first choice finished with <c>stop</c>, token
/// counts in <c>usage</c>). No model runs and nothing leaves the machine.
/// </summary>
public static partial class FakeCleanupEndpoints
{
    public const string Prefix = "/fake-cleanup";

    private const string TranscriptOpen = "<transcript>";
    private const string TranscriptClose = "</transcript>";
    private const string UserRole = "user";
    private const string StopReason = "stop";
    private const int CharsPerToken = 3;

    public static IEndpointRouteBuilder MapFakeCleanup(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup(Prefix);
        group.MapGet("health", () => Results.Ok());
        group.MapPost("v1/chat/completions", CompleteAsync);
        return routes;
    }

    private static async Task<IResult> CompleteAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        using var body = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        var user = body.RootElement.GetProperty("messages").EnumerateArray()
            .Where(message => message.GetProperty("role").GetString() == UserRole)
            .Select(message => message.GetProperty("content").GetString() ?? string.Empty)
            .LastOrDefault() ?? string.Empty;
        var transcript = user.Replace(TranscriptOpen, string.Empty, StringComparison.Ordinal)
            .Replace(TranscriptClose, string.Empty, StringComparison.Ordinal)
            .Trim();
        var cleaned = Spaces().Replace(Fillers().Replace(transcript, string.Empty), " ").Trim();
        return Results.Json(new
        {
            choices = new[] { new { message = new { role = "assistant", content = cleaned }, finish_reason = StopReason } },
            usage = new { prompt_tokens = Tokens(user.Length), completion_tokens = Tokens(cleaned.Length) },
        });
    }

    private static int Tokens(int chars) => Math.Max(1, (chars + CharsPerToken - 1) / CharsPerToken);

    [GeneratedRegex(@"(?<![\p{L}\p{N}])(?:ähm|äh)(?![\p{L}\p{N}]),?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Fillers();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
