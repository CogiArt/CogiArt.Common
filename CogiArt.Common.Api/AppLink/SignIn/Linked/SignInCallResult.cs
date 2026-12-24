// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// The answer of one call to the source. <see cref="TokenRefused"/> is the 401 of the link token, which ends derived sessions also
/// where a sealed "ended" would only mean "no yes". <see cref="DroppedAttempts"/>: applying this answer dropped the open attempts, so a
/// start that asked counts one drop as its own.
/// </summary>
public sealed record SignInCallResult(SignInResult Result, bool TokenRefused, bool DroppedAttempts = false);
