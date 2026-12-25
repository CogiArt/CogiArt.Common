// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Status;

namespace CogiArt.Common.Api.Speech.Voice;

/// <summary>
/// Whether the voice can be used now, and what the owner chose for it. Answered as <c>{ ready, reason, spokenReplies, replyVoice,
/// models, repliesChosen }</c>, the enums as strings through the app's JSON options.
/// </summary>
/// <param name="Ready">True when the local engine is set up and its service lists the voice model; does not depend on the switch for
/// spoken replies</param>
/// <param name="Reason">Why it is not ready: <c>NotConfigured</c>, <c>VoiceNotInstalled</c>, <c>Unreachable</c>, <c>Refused</c> or
/// <c>BadAnswer</c>, or <c>ModelsInstalling</c> / <c>ModelsInstallRetrying</c> while the models are still on their way; null when
/// ready</param>
/// <param name="SpokenReplies">Whether answers are read aloud by themselves</param>
/// <param name="ReplyVoice">The voice that reads them</param>
/// <param name="Models">Where the installation of the speech models stands</param>
/// <param name="RepliesChosen">Whether the owner ever set that switch; false while it is only on by default</param>
public sealed record VoiceStatus(
    bool Ready, SpeechFailureKind? Reason, bool SpokenReplies, string ReplyVoice, SpeechModelInstallState Models,
    bool RepliesChosen = false);
