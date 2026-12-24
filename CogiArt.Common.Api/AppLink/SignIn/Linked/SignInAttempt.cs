// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>One open attempt.</summary>
/// <param name="Id">Names it at the finish</param>
/// <param name="LinkId">The link it was started over</param>
/// <param name="VerifierHash">Of the verifier only the hash is kept</param>
/// <param name="CreatedUtc">Its lifetime starts here</param>
/// <param name="Address">The caller's address</param>
/// <param name="Kind">A sign-in, or a proof for one session</param>
/// <param name="SessionId">Only with a proof: the app's session that asked, the only one that may finish it</param>
public sealed record SignInAttempt(Guid Id, Guid LinkId, string VerifierHash, DateTime CreatedUtc, string Address,
    SignInKind Kind = SignInKind.Open, Guid? SessionId = null);
