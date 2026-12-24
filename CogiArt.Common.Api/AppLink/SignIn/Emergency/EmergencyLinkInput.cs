// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>The body of <see cref="SignInRoutes.Once"/>. Any text is taken: a value of the wrong form gets the answer of a wrong one.</summary>
public sealed class EmergencyLinkInput
{
    public string? Value { get; init; }
}
