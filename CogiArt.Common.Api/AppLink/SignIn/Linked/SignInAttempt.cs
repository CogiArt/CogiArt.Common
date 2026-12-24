// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>One open attempt: of the verifier only the hash is kept.</summary>
public sealed record SignInAttempt(Guid Id, Guid LinkId, string VerifierHash, DateTime CreatedUtc, string Address);
