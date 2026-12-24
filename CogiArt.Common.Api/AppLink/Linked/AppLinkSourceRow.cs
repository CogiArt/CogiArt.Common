// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Text;
using System.Text;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.Core;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>Writes a new link into the row of the source: the one place, for a connect on the web page and for a pairing by root.</summary>
internal static class AppLinkSourceRow
{
    internal static void Fill(AppLinkSource source, AppLinkGrant grant, AppLinkCode code, AppLinkSecretProtector protector, DateTime nowUtc,
        bool pairedByRoot)
    {
        source.LinkId = grant.LinkId;
        // Root's pairing reached the source on this machine only: its link says so from the first save, before any call with its token.
        source.SameServerLinkId = pairedByRoot ? grant.LinkId : null;
        source.SourceAddress = code.Address;
        source.SourceName = TextSanitizer.CleanName(grant.SourceName, AppLinkLimits.NameLength);
        source.ProtectedToken = protector.Protect(Encoding.UTF8.GetBytes(grant.Token));
        source.ProtectedLinkKey = protector.Protect(grant.LinkKey);
        source.State = AppLinkLinkState.Preview;
        source.LastCheckUtc = nowUtc;
        source.LastSuccessUtc = null;
        source.Problem = AppLinkProblem.None;
        source.ContentTag = null;
        source.Notes = null;
    }
}
