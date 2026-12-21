// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Setup;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>A setup code gate that requires no code; counts the expiry checks.</summary>
internal sealed class NoSetupCodeGate : ISetupCodeGate
{
    internal int RenewChecks { get; private set; }

    public bool IsRequired => false;

    public void Issue()
    {
    }

    public void RenewIfExpired() => RenewChecks++;

    public SetupCodeVerdict Verify(string? candidate) => new(SetupCodeCheck.Refused, null);

    public void Retire()
    {
    }
}