// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// The state of the automatic model installation for tests that are not about it: the models are ready, so a failure of the speech
/// service keeps its own kind.
/// </summary>
internal static class ReadyModels
{
    internal static SpeechModelInstallStatus Create()
    {
        var status = new SpeechModelInstallStatus();
        status.AllReady();
        return status;
    }

    /// <param name="status">The state to change</param>
    internal static void AllReady(this SpeechModelInstallStatus status)
    {
        status.Set(SpeechModelInstallState.Ready);
        status.SetInstalled(SpeechModelIds.All.ToHashSet(StringComparer.Ordinal));
    }

    /// <summary>Puts the state to one of an installation that is not finished: no model is there yet.</summary>
    /// <param name="status">The state to change</param>
    /// <param name="state">Where the installation stands</param>
    internal static void NoneYet(this SpeechModelInstallStatus status, SpeechModelInstallState state)
    {
        status.Set(state);
        status.SetInstalled(new HashSet<string>(StringComparer.Ordinal));
    }
}
