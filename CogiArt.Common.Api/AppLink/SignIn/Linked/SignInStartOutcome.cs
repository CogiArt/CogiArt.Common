// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>Either the answer with the verifier for the attempt cookie, or the refusal; not a record, so nothing prints them.</summary>
public sealed class SignInStartOutcome
{
    public SignInStartAnswer? Answer { get; init; }

    public string? Verifier { get; init; }

    /// <summary>The link of the attempt; its cookie is named after it.</summary>
    public Guid LinkId { get; init; }

    public string? Refusal { get; init; }
}
