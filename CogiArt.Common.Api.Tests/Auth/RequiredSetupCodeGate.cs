// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Setup;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>A setup code gate that requires a code and does nothing else.</summary>
internal sealed class RequiredSetupCodeGate : ISetupCodeGate
{
    public bool IsRequired => true;

    public void Issue()
    {
    }

    public void RenewIfExpired()
    {
    }

    public SetupCodeVerdict Verify(string? candidate) => new(SetupCodeCheck.Refused, null);

    public void Retire()
    {
    }
}