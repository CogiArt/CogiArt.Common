// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.PostProcess;

namespace CogiArt.Common.Demo.Api.FakeStt;

/// <summary>
/// The demo's "AI correction": no model runs. It takes the transcript line of the request (the line after <c>transcript:</c>),
/// writes its first letter in upper case and ends it with a full stop, which the correction guard accepts. It masks nothing, so the
/// names of the name list go along as they are. In the slow mode it waits <see cref="DemoCorrectionMode.SlowAnswerSeconds"/> seconds
/// first (and stops when the library's time limit cancels it). As the model of the merged post-processing (<paramref name="smooth"/>)
/// it also drops the filler words of the four languages (<see cref="SpeechFillerWords"/>).
/// </summary>
/// <param name="slow">True when the answer comes only after the wait</param>
/// <param name="smooth">True when it also drops filler words (the merged post-processing)</param>
public sealed class DemoCorrectionModel(bool slow, bool smooth = false) : ISpeechCorrectionModel
{
    public const string Id = "demo-correction";

    private const string TranscriptLine = "transcript:";
    private const char LineBreak = '\n';
    private const string FullStop = ".";
    private static readonly char[] SentenceEnds = ['.', '!', '?'];

    public string ModelId => Id;

    public bool MasksText => false;

    public string Mask(string text) => text;

    public bool MayCarry(string term) => true;

    public bool HasLeftover(string answer) => false;

    public async Task<SpeechCorrectionAnswer> CompleteAsync(SpeechCorrectionRequest request, CancellationToken cancellationToken)
    {
        if (slow)
        {
            await Task.Delay(TimeSpan.FromSeconds(DemoCorrectionMode.SlowAnswerSeconds), cancellationToken);
        }

        var transcript = Transcript(request.Message);
        var corrected = Correct(smooth ? DemoFillers.Drop(transcript) : transcript);
        return new SpeechCorrectionAnswer(true, corrected, Truncated: false, ReasoningOnly: false, InputTokens: 0, OutputTokens: 0);
    }

    private static string Transcript(string message)
    {
        var lines = message.Split(LineBreak);
        var marker = Array.LastIndexOf(lines, TranscriptLine);
        return marker < 0 ? string.Empty : string.Join(LineBreak, lines.Skip(marker + 1)).Trim();
    }

    private static string Correct(string text)
    {
        if (text.Length == 0)
        {
            return text;
        }

        var capitalised = char.ToUpper(text[0], CultureInfo.InvariantCulture) + text[1..];
        return capitalised.EndsWith(SentenceEnds) ? capitalised : capitalised + FullStop;
    }
}
