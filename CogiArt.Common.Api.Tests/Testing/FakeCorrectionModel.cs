// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.Speech.Correction;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// A correction model for tests. Without masking it passes the text through; with masking it replaces each name of
/// <paramref name="maskedNames"/> by a token <c>NAME-000n</c> on the way to the model and restores the tokens in the answer, as an app
/// with a pseudonymising session does. It records every request it got.
/// </summary>
/// <param name="answer">Writes the answer from the request; may wait on the token or ignore it</param>
/// <param name="maskedNames">The names to mask; empty for a model that masks nothing</param>
internal sealed partial class FakeCorrectionModel(
    Func<SpeechCorrectionRequest, CancellationToken, Task<SpeechCorrectionAnswer>> answer, params string[] maskedNames)
    : ISpeechCorrectionModel
{
    internal const string Id = "correction-model";
    private const string TokenPrefix = "NAME-000";

    internal List<SpeechCorrectionRequest> Requests { get; } = [];

    public string ModelId => Id;

    public SpeechCloudService? CloudService { get; set; } = new(Id);

    public bool MasksText => maskedNames.Length > 0;

    internal static FakeCorrectionModel Says(string content, int inputTokens = 0, int outputTokens = 0) =>
        new((_, _) => Task.FromResult(new SpeechCorrectionAnswer(true, content, false, false, inputTokens, outputTokens)));

    public string Mask(string text)
    {
        for (var index = 0; index < maskedNames.Length; index++)
        {
            text = text.Replace(maskedNames[index], TokenPrefix + (index + 1), StringComparison.Ordinal);
        }

        return text;
    }

    public bool MayCarry(string term) => !maskedNames.Any(name => term.Contains(name, StringComparison.OrdinalIgnoreCase));

    public bool HasLeftover(string answer) => Token().IsMatch(answer);

    public async Task<SpeechCorrectionAnswer> CompleteAsync(SpeechCorrectionRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        var result = await answer(request, cancellationToken);
        return result.Content is null ? result : result with { Content = Restore(result.Content) };
    }

    private string Restore(string content)
    {
        for (var index = 0; index < maskedNames.Length; index++)
        {
            content = content.Replace(TokenPrefix + (index + 1), maskedNames[index], StringComparison.Ordinal);
        }

        return content;
    }

    [GeneratedRegex(@"\b(?:NAME|MAIL|TEL)-\d{4}\b")]
    private static partial Regex Token();
}
