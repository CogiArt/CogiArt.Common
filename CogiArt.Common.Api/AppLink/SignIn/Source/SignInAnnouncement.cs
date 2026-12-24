// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>A request for a proof the linked app's own server announced over its link.</summary>
internal sealed record SignInAnnouncement(Guid LinkId, Guid AttemptId, string VerifierHash, DateTime AnnouncedUtc);
