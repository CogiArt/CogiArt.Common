// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Sections;

namespace CogiArt.Common.Api.Speech.Shared;

/// <summary>Takes the source's name list when every entry keeps the limits of an own one.</summary>
public sealed class SpeechGlossarySectionConsumer : IAppLinkSectionConsumer
{
    public string Section => AppLinkProtocol.SpeechGlossarySection;

    public bool Accepts(byte[] content) => SharedGlossaryReader.Parse(content) is not null;
}
