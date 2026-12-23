// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.Speech.Install;

namespace CogiArt.Common.Api.Speech.Shared;

/// <summary>Takes the source's speech settings when they are complete and name known values.</summary>
/// <param name="installTrigger">Installs the local models the new settings name</param>
public sealed class SpeechSectionConsumer(SpeechModelInstallTrigger installTrigger) : IAppLinkSectionConsumer
{
    public string Section => AppLinkProtocol.SpeechSection;

    public bool Accepts(byte[] content) => SharedSpeechReader.Parse(content) is not null;

    public void Taken() => installTrigger.Request();
}
