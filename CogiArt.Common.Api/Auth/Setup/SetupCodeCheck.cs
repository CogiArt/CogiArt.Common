// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Setup;

/// <summary>The verdict of the setup code gate on one candidate.</summary>
public enum SetupCodeCheck
{
    Accepted = 0,
    Refused = 1,
    Blocked = 2,
}